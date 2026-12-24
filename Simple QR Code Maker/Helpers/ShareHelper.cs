using Simple_QR_Code_Maker.Models;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Storage;
using Windows.Storage.Streams;
using WinRT.Interop;

namespace Simple_QR_Code_Maker.Helpers;

internal static class ShareHelper
{
    private static DataTransferManager? pendingManager;
    private static TypedEventHandler<DataTransferManager, DataRequestedEventArgs>? pendingHandler;

    public static bool CanShareQrCode(BarcodeImageItem code)
    {
        return !string.IsNullOrWhiteSpace(code.CodeAsText)
            && code.CodeAsBitmap is { PixelWidth: > 0, PixelHeight: > 0 } bitmap
            && bitmap.PixelBuffer.Length >= (long)bitmap.PixelWidth * bitmap.PixelHeight * 4;
    }

    public static async Task ShareQrCodesAsync(IReadOnlyList<BarcodeImageItem> codes)
    {
        if (codes.Count == 0 || codes.Any(code => !CanShareQrCode(code)))
            throw new InvalidOperationException("No shareable QR Codes. Each code must have content and a rendered image.");

        StorageFolder folder = await ApplicationData.Current.TemporaryFolder.CreateFolderAsync(
            "SharedQrCodes", CreationCollisionOption.OpenIfExists);
        List<StorageFile> files = [];

        foreach (BarcodeImageItem code in codes)
        {
            StorageFile file = await folder.CreateFileAsync(
                $"{code.CodeAsText.ToSafeFileName()}.png", CreationCollisionOption.GenerateUniqueName);
            if (!await code.SaveCodeAsPngFile(file))
                throw new IOException("Could not prepare PNG for sharing.");

            files.Add(file);
        }

        ShowShareUI(data =>
        {
            data.Properties.Title = codes.Count == 1 ? "Share_OneQrCode".GetLocalized() : "Share_MultipleQrCodes".GetLocalized();
            data.Properties.Description = string.Join(Environment.NewLine, codes.Select(code => code.CodeAsText));
            IStorageItem[] items = [.. files];
            data.SetStorageItems(items);
            if (files.Count == 1)
                data.SetBitmap(RandomAccessStreamReference.CreateFromFile(files[0]));
        });
    }

    public static void ShareDecodedText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new InvalidOperationException("No decoded content to share.");

        ShowShareUI(data =>
        {
            data.Properties.Title = "Share_DecodedCodes".GetLocalized();
            data.SetText(text);
        });
    }

    private static void ShowShareUI(Action<DataPackage> populateData)
    {
        CrashReporting.AddAction("Showing share dialog");
        IntPtr hwnd = WindowNative.GetWindowHandle(App.MainWindow);
        // Use the Windows SDK projection's interop class: a [ComImport] interface needs built-in COM,
        // which Native AOT does not have.
        DataTransferManager manager = DataTransferManagerInterop.GetForWindow(hwnd);

        // A dismissed share dialog may never request data. Replace its handler before sharing again.
        ClearPendingRequest();
        pendingManager = manager;
        pendingHandler = (_, args) =>
        {
            ClearPendingRequest();
            try
            {
                populateData(args.Request.Data);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to provide shared content: {ex}");
                args.Request.FailWithDisplayText("Share_PrepareContentFailed".GetLocalized());
            }
        };
        manager.DataRequested += pendingHandler;

        try
        {
            DataTransferManagerInterop.ShowShareUIForWindow(hwnd);
        }
        catch
        {
            ClearPendingRequest();
            throw;
        }
    }

    private static void ClearPendingRequest()
    {
        if (pendingManager is not null && pendingHandler is not null)
            pendingManager.DataRequested -= pendingHandler;

        pendingManager = null;
        pendingHandler = null;
    }
}
