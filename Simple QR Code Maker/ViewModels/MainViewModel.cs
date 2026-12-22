using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Simple_QR_Code_Maker.Contracts.Services;
using Simple_QR_Code_Maker.Contracts.ViewModels;
using Simple_QR_Code_Maker.Controls;
using Simple_QR_Code_Maker.Extensions;
using Simple_QR_Code_Maker.Helpers;
using Simple_QR_Code_Maker.Models;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using WinRT.Interop;
using ZXing.QrCode.Internal;

namespace Simple_QR_Code_Maker.ViewModels;

public partial class MainViewModel : ObservableRecipient, INavigationAware, INavigationStateProvider, ITitleBarBackNavigation
{
    private const int LargeBatchThreshold = 24;
    private const int PreviewBatchSize = LargeBatchThreshold;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSaveImage))]
    public partial string UrlText { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSaveImage))]
    public partial ObservableCollection<BarcodeImageItem> QrCodeBitmaps { get; set; } = [];

    private readonly List<RequestedQrCodeItem> requestedQrCodes = [];
    private readonly HashSet<string> commonBrandCodes = [with(StringComparer.Ordinal)];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRequestedCodes))]
    [NotifyPropertyChangedFor(nameof(IsLargeBatchPreview))]
    [NotifyPropertyChangedFor(nameof(IsBulkClipboardEnabled))]
    [NotifyPropertyChangedFor(nameof(IsBulkClipboardDisabled))]
    [NotifyPropertyChangedFor(nameof(BulkClipboardRestrictionText))]
    [NotifyPropertyChangedFor(nameof(PreviewSummaryText))]
    [NotifyCanExecuteChangedFor(nameof(LoadMorePreviewsCommand))]
    [NotifyCanExecuteChangedFor(nameof(SavePngCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveSvgCommand))]
    [NotifyCanExecuteChangedFor(nameof(SavePngAsZipCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveSvgAsZipCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveBothCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveBothAsZipCommand))]
    [NotifyCanExecuteChangedFor(nameof(CopyPngToClipboardCommand))]
    [NotifyCanExecuteChangedFor(nameof(CopySvgToClipboardCommand))]
    [NotifyCanExecuteChangedFor(nameof(CopySvgTextToClipboardCommand))]
    [NotifyCanExecuteChangedFor(nameof(CopyBothToClipboardCommand))]
    [NotifyCanExecuteChangedFor(nameof(PrintCommand))]
    public partial int RequestedCodeCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLoadMorePreviews))]
    [NotifyPropertyChangedFor(nameof(PreviewSummaryText))]
    [NotifyCanExecuteChangedFor(nameof(LoadMorePreviewsCommand))]
    public partial int LoadedPreviewCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BulkOperationStatusText))]
    public partial int BulkOperationCompletedItemCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BulkOperationStatusText))]
    public partial int BulkOperationTotalItemCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBulkClipboardEnabled))]
    [NotifyPropertyChangedFor(nameof(BulkOperationStatusText))]
    [NotifyCanExecuteChangedFor(nameof(SavePngCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveSvgCommand))]
    [NotifyCanExecuteChangedFor(nameof(SavePngAsZipCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveSvgAsZipCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveBothCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveBothAsZipCommand))]
    [NotifyCanExecuteChangedFor(nameof(CopyPngToClipboardCommand))]
    [NotifyCanExecuteChangedFor(nameof(CopySvgToClipboardCommand))]
    [NotifyCanExecuteChangedFor(nameof(CopySvgTextToClipboardCommand))]
    [NotifyCanExecuteChangedFor(nameof(CopyBothToClipboardCommand))]
    [NotifyCanExecuteChangedFor(nameof(PrintCommand))]
    public partial bool IsBulkOperationRunning { get; set; }

    [ObservableProperty]
    public partial string PlaceholderText { get; set; } = "Main_InputExample".GetLocalized();

    private readonly string[] placeholdersList =
    [
        "http://example.com",
        "https://www.wikipedia.org",
        "https://www.JoeFinApps.com",
        "https://github.com",
        "https://github.com/TheJoeFin/Simple-QR-Code-Maker",
        "https://github.com/TheJoeFin/Text-Grab",
        "https://github.com/TheJoeFin/Simple-Icon-File-Maker"
    ];

    [ObservableProperty]
    public partial Windows.UI.Color BackgroundColor { get; set; } = Windows.UI.Color.FromArgb(255, 255, 255, 255);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentEmojiPreviewForegroundBrush))]
    [NotifyPropertyChangedFor(nameof(FrameAccentColor))]
    public partial Windows.UI.Color ForegroundColor { get; set; } = Windows.UI.Color.FromArgb(255, 0, 0, 0);

    [ObservableProperty]
    public partial ErrorCorrectionOptions SelectedOption { get; set; } = new("M", "Correction_Medium".GetLocalized(), ErrorCorrectionLevel.M);

    [ObservableProperty]
    public partial double QrPaddingModules { get; set; } = 2.0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFrameTextVisible))]
    [NotifyPropertyChangedFor(nameof(IsFrameFallbackInfoVisible))]
    [NotifyPropertyChangedFor(nameof(FrameTextHeader))]
    [NotifyPropertyChangedFor(nameof(FrameTextPlaceholder))]
    public partial QrFramePreset FramePreset { get; set; } = QrFramePreset.None;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFrameFallbackInfoVisible))]
    [NotifyPropertyChangedFor(nameof(FrameTextHeader))]
    public partial QrFrameTextSource FrameTextSource { get; set; } = QrFrameTextSource.Manual;

    [ObservableProperty]
    public partial string FrameText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsFaqPaneOpen { get; set; } = false;

    [ObservableProperty]
    public partial bool IsHistoryPaneOpen { get; set; } = false;

    // These turn on the first time each part of the page is needed and then stay on, so launch
    // does not pay for UI that is hidden.
    [ObservableProperty]
    public partial bool IsFaqPaneLoaded { get; private set; } = false;

    [ObservableProperty]
    public partial bool IsHistoryPaneLoaded { get; private set; } = false;

    [ObservableProperty]
    public partial bool AreExportActionsLoaded { get; private set; } = false;

    [ObservableProperty]
    public partial bool AreTeachingTipsLoaded { get; private set; } = false;

    /// <summary>
    /// The latest request to open the FAQ pane, for a pane that is only created by that request.
    /// </summary>
    [ObservableProperty]
    public partial RequestPaneChange? LastFaqRequest { get; private set; }

    partial void OnIsFaqPaneOpenChanged(bool value) => IsFaqPaneLoaded |= value;

    partial void OnIsHistoryPaneOpenChanged(bool value) => IsHistoryPaneLoaded |= value;

    partial void OnRequestedCodeCountChanged(int value) => AreExportActionsLoaded |= value > 0;

    partial void OnShowAddButtonTeachingTipChanged(bool value) => AreTeachingTipsLoaded |= value;

    partial void OnShowHistoryButtonTeachingTipChanged(bool value) => AreTeachingTipsLoaded |= value;

    partial void OnShowBrandButtonTeachingTipChanged(bool value) => AreTeachingTipsLoaded |= value;

    partial void OnShowBrandUrlWarningTipChanged(bool value) => AreTeachingTipsLoaded |= value;

    [ObservableProperty]
    public partial ObservableCollection<HistoryItem> HistoryItems { get; set; } = [];

    [ObservableProperty]
    public partial HistoryItem? SelectedHistoryItem { get; set; } = null;

    [ObservableProperty]
    public partial ObservableCollection<BrandItem> BrandItems { get; set; } = [];

    [ObservableProperty]
    public partial BrandItem? SelectedBrand { get; set; } = null;
    public ObservableCollection<ColorPickerListItem> ForegroundBrandColorItems { get; } = [];

    public ObservableCollection<ColorPickerListItem> BackgroundBrandColorItems { get; } = [];

    public ObservableCollection<ColorPickerListItem> ForegroundRecentColorItems { get; } = [];

    public ObservableCollection<ColorPickerListItem> BackgroundRecentColorItems { get; } = [];

    private bool _isApplyingBrand = false;

    [ObservableProperty]
    public partial string NewBrandName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IncludeForeground { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeBackground { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeUrl { get; set; }

    [ObservableProperty]
    public partial bool IncludeCenterImage { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeErrorCorrection { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeFrame { get; set; } = true;

    [ObservableProperty]
    public partial bool IsNewBrandFormVisible { get; set; }

    private MultiLineCodeMode MultiLineCodeMode = MultiLineCodeMode.OneLineOneCode;
    private string BaseText = string.Empty;
    private bool WarnWhenNotUrl = true;
    private bool WarnWhenLikelyRedirector = RedirectorWarningSettingsHelper.DefaultWarnWhenLikelyRedirector;
    private bool HideMinimumSizeText = false;
    private bool UseAutoBrands = false;
    private bool RecommendUsingBrandThemes = true;
    private string QuickSaveLocation = string.Empty;
    private int AppLaunchCount = 0;
    private bool HasUsedAddButton = false;
    private bool HasUsedHistoryButton = false;
    private bool HasUsedBrandButton = false;
    private BrandUrlMissingBehavior BrandUrlMissingBehavior = BrandUrlMissingBehavior.Warn;
    private BrandUrlMismatchBehavior BrandUrlMismatchBehavior = BrandUrlMismatchBehavior.Warn;
    private bool HasSeenBrandUrlWarningTip = false;
    private (string Title, string Message)? _pendingBrandUrlWarning;
    private IReadOnlyList<string> SafeRedirectorDomains = [];
    private QrContentKind currentContentKind = QrContentKind.PlainText;
    private MultiLineCodeMode? multiLineCodeModeOverride = null;
    private readonly Dictionary<string, (System.Drawing.Bitmap? Logo, string? Svg)> _brandLogoCache = [];

    [ObservableProperty]
    public partial bool ShowSaveBothButton { get; set; } = false;

    [ObservableProperty]
    public partial bool ShowPrintButton { get; set; } = false;

    [ObservableProperty]
    public partial bool ShowZipSaveOptions { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowMainNavigationButtons { get; set; } = false;

    [ObservableProperty]
    public partial bool CanPasteText { get; set; } = false;

    [ObservableProperty]
    public partial bool CanPasteLogoImage { get; set; } = false;

    [ObservableProperty]
    public partial bool UseSingleCodeForVCardByDefault { get; set; } = false;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsImageLogoPickerMode))]
    [NotifyPropertyChangedFor(nameof(IsEmojiLogoPickerMode))]
    public partial int LogoPickerModeIndex { get; set; } = 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentEmojiFontFamily))]
    [NotifyPropertyChangedFor(nameof(IsColorEmojiFontEnabled))]
    [NotifyPropertyChangedFor(nameof(CurrentEmojiPreviewForegroundBrush))]
    public partial int EmojiStyleIndex { get; set; } = 0;

    [ObservableProperty]
    public partial EmojiLogoOption? SelectedEmojiOption { get; set; } = null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasImageLogoSelection))]
    [NotifyPropertyChangedFor(nameof(HasEmojiLogoSelection))]
    [NotifyPropertyChangedFor(nameof(CanRemoveLogoBackground))]
    public partial bool IsEmojiLogoSelected { get; set; } = false;

    [ObservableProperty]
    public partial bool ShowAddButtonTeachingTip { get; set; } = false;

    [ObservableProperty]
    public partial bool ShowHistoryButtonTeachingTip { get; set; } = false;

    [ObservableProperty]
    public partial bool ShowBrandButtonTeachingTip { get; set; } = false;

    [ObservableProperty]
    public partial bool ShowBrandUrlWarningTip { get; set; } = false;

    [ObservableProperty]
    public partial bool ShowChangelog { get; set; } = false;

    /// <summary>
    /// The version recorded on the previous run, or null on a first run. Stays at the previous
    /// version for the whole session so a changelog can show what changed since it.
    /// </summary>
    [ObservableProperty]
    public partial string? LastRunVersion { get; set; } = null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowMarkRedirectorSafeAction))]
    [NotifyPropertyChangedFor(nameof(ShowRedirectorSettingsAction))]
    public partial bool ShowCodeInfoBar { get; set; } = false;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowMarkRedirectorSafeAction))]
    [NotifyPropertyChangedFor(nameof(ShowRedirectorSettingsAction))]
    public partial InfoBarSeverity CodeInfoBarSeverity { get; set; } = InfoBarSeverity.Success;

    [ObservableProperty]
    public partial string CodeInfoBarTitle { get; set; } = "Main_CodeCopied".GetLocalized();

    [ObservableProperty]
    public partial string CodeInfoBarMessage { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowMarkRedirectorSafeAction))]
    [NotifyPropertyChangedFor(nameof(ShowRedirectorSettingsAction))]
    [NotifyPropertyChangedFor(nameof(RedirectorSafeActionText))]
    public partial string CurrentRedirectorWarningDomain { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SavedFolderPath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowBackButton { get; set; } = false;

    public bool CanUseTitleBarBack => ShowBackButton;

    [ObservableProperty]
    public partial System.Drawing.Bitmap? LogoImage { get; set; } = null;

    [ObservableProperty]
    public partial string? LogoSvgContent { get; set; } = null;

    [ObservableProperty]
    public partial bool HasLogo { get; set; } = false;

    [ObservableProperty]
    public partial BitmapImage? LogoPreviewImage { get; set; } = null;

    [ObservableProperty]
    public partial bool IsBackgroundRemovalAvailable { get; set; } = false;

    [ObservableProperty]
    public partial bool IsSpreadsheetImportAvailable { get; set; } = false;

    [ObservableProperty]
    public partial double LogoPaddingPixels { get; set; } = 4.0;

    [ObservableProperty]
    public partial double LogoSizePercentage { get; set; } = 15;

    [ObservableProperty]
    public partial double LogoSizeMaxPercentage { get; set; } = 20;

    [ObservableProperty]
    public partial string? CurrentLogoPath { get; set; } = null;

    private double MinSizeScanDistanceScaleFactor = 1;

    private readonly DispatcherTimer copyInfoBarTimer = new();
    private bool _suppressEmojiSelectionChanges = false;
    private int _emojiPreviewRefreshVersion = 0;
    private bool _areEmojiPreviewsStale = true;
    private bool _isLogoFlyoutOpen;

    // Saving writes the whole collection, so nothing may be saved until these finish loading.
    private Task _historyLoadTask = Task.CompletedTask;
    private Task _brandLoadTask = Task.CompletedTask;
    private bool _isHistoryLoaded;
    private bool _areBrandsLoaded;
    private bool _isLoadingHistoryItems;
    private bool _isLoadingBrandItems;
    private NavigationRestoreState? backNavigationState = null;

    // Until OnNavigatedTo finishes, the page does not reflect its navigation parameter yet, so
    // leaving early must keep that parameter instead of saving a half-loaded page.
    private bool isNavigationLoading;
    private object? loadingNavigationParameter;

    public bool ShowMarkRedirectorSafeAction => IsRedirectorInfoBarActive && !string.IsNullOrWhiteSpace(CurrentRedirectorWarningDomain);

    public bool ShowRedirectorSettingsAction => ShowMarkRedirectorSafeAction;

    public string RedirectorSafeActionText => string.IsNullOrWhiteSpace(CurrentRedirectorWarningDomain)
        ? string.Empty
        : "Main_MarkRedirectorSafe".FormatLocalized(CurrentRedirectorWarningDomain);

    private bool IsRedirectorInfoBarActive => ShowCodeInfoBar
        && CodeInfoBarSeverity == InfoBarSeverity.Warning;

    private void SetCodeInfoBarTitle(string title)
    {
        CurrentRedirectorWarningDomain = string.Empty;
        CodeInfoBarTitle = title;
    }

    public ObservableCollection<EmojiLogoOption> EmojiOptions { get; } =
    [
        .. EmojiLogoPresets.All.Select(static preset => new EmojiLogoOption(preset.Emoji, preset.Name)),
    ];

    public bool IsFrameTextVisible => FramePreset != QrFramePreset.None;

    public bool IsFrameFallbackInfoVisible => IsFrameTextVisible && FrameTextSource == QrFrameTextSource.ContentSummary;

    public string FrameTextHelperText => "Frame_FallbackHelp".GetLocalized();

    public string FrameTextHeader => !IsFrameTextVisible
        ? string.Empty
        : FrameTextSource == QrFrameTextSource.ContentSummary
            ? "Frame_FallbackLabel".GetLocalized()
            : FramePreset switch
            {
                QrFramePreset.RoundedFrame => "Frame_BannerText".GetLocalized(),
                QrFramePreset.CornerCallout => "Frame_CalloutText".GetLocalized(),
                QrFramePreset.BottomLabel => "Frame_LabelText".GetLocalized(),
                _ => string.Empty,
            };

    public string FrameTextPlaceholder => LocalizedDisplay.FrameOption(FramePreset).DefaultText;

    partial void OnSelectedHistoryItemChanged(HistoryItem? value)
    {
        if (value is null)
            return;

        IsHistoryPaneOpen = false;
        ApplyDesignState(QrCodeDesignStateMapper.FromHistoryItem(value));

        SelectedHistoryItem = null;
    }

    private MultiLineCodeMode GetEffectiveMultiLineCodeMode()
    {
        return multiLineCodeModeOverride ?? MultiLineCodeMode;
    }

    public bool UseSingleCodeForCurrentDocument
    {
        get
        {
            if (multiLineCodeModeOverride.HasValue)
                return multiLineCodeModeOverride.Value == MultiLineCodeMode.MultilineOneCode;

            return currentContentKind == QrContentKind.VCard && UseSingleCodeForVCardByDefault;
        }
    }

    private void SetCurrentDocumentMetadata(QrContentKind contentKind, MultiLineCodeMode? overrideMode)
    {
        currentContentKind = contentKind;
        multiLineCodeModeOverride = overrideMode;
        OnPropertyChanged(nameof(UseSingleCodeForCurrentDocument));
    }

    private void ApplyDocumentText(
        string text,
        QrContentKind contentKind = QrContentKind.PlainText,
        MultiLineCodeMode? overrideMode = null)
    {
        SetCurrentDocumentMetadata(contentKind, overrideMode);
        UrlText = text;
    }

    private void AppendDocumentText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        string normalizedText = text.TrimEnd('\r', '\n');
        string updatedText = string.IsNullOrWhiteSpace(UrlText)
            ? normalizedText
            : UrlText + "\r" + normalizedText;
        ApplyDocumentText(updatedText);
    }

    private void RefreshCodesFromMultiLineOptionChange()
    {
        debounceTimer.Stop();
        debounceTimer.Start();
    }

    partial void OnUseSingleCodeForVCardByDefaultChanged(bool value)
    {
        OnPropertyChanged(nameof(UseSingleCodeForCurrentDocument));
    }

    private async Task LoadLogoFromHistory(string logoPath)
    {
        try
        {
            if (!File.Exists(logoPath))
            {
                RemoveLogo();
                return;
            }
            StorageFile file = await StorageFile.GetFileFromPathAsync(logoPath);
            await LoadLogoFromStorageFileAsync(file);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to load logo from history: {ex.Message}");
            LogoImage?.Dispose();
            LogoImage = null;
            LogoSvgContent = null;
            CurrentLogoPath = null;
            IsEmojiLogoSelected = false;
        }
    }

    private EmojiLogoStyle GetSelectedEmojiStyle()
    {
        return EmojiStyleIndex switch
        {
            1 => EmojiLogoStyle.ThreeDimensional,
            _ => EmojiLogoStyle.Monochrome,
        };
    }

    private static int GetEmojiStyleIndex(EmojiLogoStyle? style)
    {
        return style switch
        {
            EmojiLogoStyle.ThreeDimensional => 1,
            _ => 0,
        };
    }

    private EmojiLogoOption GetOrCreateEmojiOption(string emoji)
    {
        EmojiLogoOption? existing = EmojiOptions.FirstOrDefault(option => option.Emoji == emoji);
        if (existing is not null)
            return existing;

        EmojiLogoOption created = new(emoji, emoji);
        EmojiOptions.Insert(0, created);
        InvalidateEmojiPreviews();
        return created;
    }

    private async Task ApplyEmojiLogoAsync(EmojiLogoOption option, bool persistToDisk)
    {
        try
        {
            LogoImageResult emojiResult = await logoService.CreateEmojiLogoAsync(option.Emoji, GetSelectedEmojiStyle(), ForegroundColor);
            LogoImage?.Dispose();
            LogoSvgContent = emojiResult.SvgContent;
            LogoImage = emojiResult.LogoImage;
            IsEmojiLogoSelected = true;
            LogoPickerModeIndex = 1;
            CurrentLogoPath = null;

            if (persistToDisk)
                await SaveLogoImageToDisk();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to render emoji logo: {ex.Message}");
            ShowLogoLoadFailure("Main_EmojiRenderFailed".GetLocalized());
        }
    }

    private async Task RestoreEmojiLogoAsync(string emoji, EmojiLogoStyle? style, string? logoPath)
    {
        _suppressEmojiSelectionChanges = true;
        EmojiStyleIndex = GetEmojiStyleIndex(style);
        SelectedEmojiOption = GetOrCreateEmojiOption(emoji);
        _suppressEmojiSelectionChanges = false;

        if (SelectedEmojiOption is null)
            return;

        await ApplyEmojiLogoAsync(SelectedEmojiOption, persistToDisk: false);

        if (!string.IsNullOrWhiteSpace(logoPath) && File.Exists(logoPath))
            CurrentLogoPath = logoPath;
        else
            await SaveLogoImageToDisk();
    }

    private async Task RestoreLogoAsync(string? logoPath, string? logoEmoji, EmojiLogoStyle? logoEmojiStyle, bool clearWhenMissing)
    {
        if (!string.IsNullOrWhiteSpace(logoEmoji))
        {
            await RestoreEmojiLogoAsync(logoEmoji, logoEmojiStyle, logoPath);
            return;
        }

        if (!string.IsNullOrWhiteSpace(logoPath))
        {
            await LoadLogoFromHistory(logoPath);
            return;
        }

        if (clearWhenMissing)
            RemoveLogo();
    }

    public ObservableCollection<ErrorCorrectionOptions> ErrorCorrectionLevels { get; set; } = [with(allCorrectionLevels)];

    private static readonly List<ErrorCorrectionOptions> allCorrectionLevels =
    [
        new("L", "Correction_Low".GetLocalized(), ErrorCorrectionLevel.L),
        new("M", "Correction_Medium".GetLocalized(), ErrorCorrectionLevel.M),
        new("Q", "Correction_Quarter".GetLocalized(), ErrorCorrectionLevel.Q),
        new("H", "Correction_High".GetLocalized(), ErrorCorrectionLevel.H),
    ];

    partial void OnSelectedOptionChanged(ErrorCorrectionOptions value)
    {
        if (!_isApplyingBrand)
            SelectedBrand = null;

        // Ensure logo size doesn't exceed the new error correction level's maximum
        if (LogoSizePercentage > LogoSizeMaxPercentage)
        {
            LogoSizePercentage = LogoSizeMaxPercentage;
        }
        OnPropertyChanged(nameof(LogoSizeMaxPercentage));

        LogoSizeMaxPercentage = BarcodeHelpers.GetMaxLogoSizePercentage(value.ErrorCorrectionLevel);

        if (!_isApplyingBrand)
        {
            debounceTimer.Stop();
            debounceTimer.Start();
        }
    }

    partial void OnBackgroundColorChanged(Windows.UI.Color value)
    {
        if (!_isApplyingBrand)
        {
            SelectedBrand = null;
            debounceTimer.Stop();
            debounceTimer.Start();
        }
    }

    partial void OnForegroundColorChanged(Windows.UI.Color value)
    {
        if (!_isApplyingBrand)
        {
            SelectedBrand = null;
            debounceTimer.Stop();
            debounceTimer.Start();
        }

        InvalidateEmojiPreviews();

        if (_suppressEmojiSelectionChanges || !IsEmojiLogoSelected || SelectedEmojiOption is null || EmojiStyleIndex != 0)
            return;

        _ = ApplyEmojiLogoAsync(SelectedEmojiOption, persistToDisk: true);
    }

    partial void OnLogoImageChanged(System.Drawing.Bitmap? value)
    {
        if (!_isApplyingBrand)
            SelectedBrand = null;
        HasLogo = value != null;
        OnPropertyChanged(nameof(HasImageLogoSelection));
        OnPropertyChanged(nameof(HasEmojiLogoSelection));
        OnPropertyChanged(nameof(CanRemoveLogoBackground));

        if (HasLogo)
        {
            if (SelectedOption.ErrorCorrectionLevel == ErrorCorrectionLevel.L && ErrorCorrectionLevels.Count > 1)
            {
                SelectedOption = ErrorCorrectionLevels[1];
            }

            if (ErrorCorrectionLevels.Count > 0
                && ErrorCorrectionLevels[0].ErrorCorrectionLevel == ErrorCorrectionLevel.L)
                ErrorCorrectionLevels.RemoveAt(0);
        }
        else
        {
            if (ErrorCorrectionLevels.Count == 3)
                ErrorCorrectionLevels.Insert(0, new("L", "Correction_Low".GetLocalized(), ErrorCorrectionLevel.L));
        }

        _ = UpdateLogoPreviewImageAsync(value);

        if (!_isApplyingBrand)
        {
            debounceTimer.Stop();
            debounceTimer.Start();
        }
    }

    partial void OnCurrentLogoPathChanged(string? value)
    {
        if (!_isApplyingBrand)
            debounceTimer.Start();
    }

    private async Task UpdateLogoPreviewImageAsync(System.Drawing.Bitmap? bitmap)
    {
        try
        {
            LogoPreviewImage = await logoService.CreateBitmapImageAsync(bitmap);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to create logo preview: {ex.Message}");
            LogoPreviewImage = null;
        }
    }

    partial void OnLogoSvgContentChanged(string? value)
    {
        OnPropertyChanged(nameof(IsSvgLogo));
        OnPropertyChanged(nameof(CanRemoveLogoBackground));
    }

    partial void OnIsBackgroundRemovalAvailableChanged(bool value)
    {
        OnPropertyChanged(nameof(CanRemoveLogoBackground));
    }

    public bool IsSvgLogo => LogoSvgContent != null;

    public bool CanRemoveLogoBackground => IsBackgroundRemovalAvailable && !IsSvgLogo && HasImageLogoSelection;

    public bool IsImageLogoPickerMode => LogoPickerModeIndex == 0;

    public bool IsEmojiLogoPickerMode => LogoPickerModeIndex == 1;

    public bool HasImageLogoSelection => HasLogo && !IsEmojiLogoSelected;

    public bool HasEmojiLogoSelection => HasLogo && IsEmojiLogoSelected;

    public FontFamily CurrentEmojiFontFamily => new(EmojiLogoHelper.GetFontFamilyName(GetSelectedEmojiStyle()));

    public bool IsColorEmojiFontEnabled => EmojiLogoHelper.IsColorFontEnabled(GetSelectedEmojiStyle());

    public Brush CurrentEmojiPreviewForegroundBrush => new SolidColorBrush(ForegroundColor);

    public string SelectedEmojiStyleLabel => EmojiStyleIndex switch
    {
        1 => "Main_EmojiStyleColor".GetLocalized(),
        _ => "Main_EmojiStyleSolid".GetLocalized(),
    };

    partial void OnLogoPickerModeIndexChanged(int value)
    {
        OnPropertyChanged(nameof(IsImageLogoPickerMode));
        OnPropertyChanged(nameof(IsEmojiLogoPickerMode));
        RefreshVisibleEmojiPreviews();
    }

    partial void OnEmojiStyleIndexChanged(int value)
    {
        OnPropertyChanged(nameof(CurrentEmojiFontFamily));
        OnPropertyChanged(nameof(IsColorEmojiFontEnabled));
        OnPropertyChanged(nameof(CurrentEmojiPreviewForegroundBrush));
        OnPropertyChanged(nameof(SelectedEmojiStyleLabel));
        InvalidateEmojiPreviews();

        if (_suppressEmojiSelectionChanges || !IsEmojiLogoSelected || SelectedEmojiOption is null)
            return;

        _ = ApplyEmojiLogoAsync(SelectedEmojiOption, persistToDisk: true);
    }

    partial void OnSelectedEmojiOptionChanged(EmojiLogoOption? value)
    {
        if (_suppressEmojiSelectionChanges || value is null)
            return;

        _ = ApplyEmojiLogoAsync(value, persistToDisk: true);
    }

    public void OnLogoFlyoutOpened()
    {
        _isLogoFlyoutOpen = true;
        RefreshVisibleEmojiPreviews();
        _ = CheckBackgroundRemovalAvailability();
    }

    public void OnLogoFlyoutClosed() => _isLogoFlyoutOpen = false;

    private void InvalidateEmojiPreviews()
    {
        // Cancels any batch still rendering with the old color or style.
        Interlocked.Increment(ref _emojiPreviewRefreshVersion);
        _areEmojiPreviewsStale = true;
        RefreshVisibleEmojiPreviews();
    }

    // Rendering every preview is expensive, so only do it while the emoji list is on screen.
    private void RefreshVisibleEmojiPreviews()
    {
        if (_areEmojiPreviewsStale && _isLogoFlyoutOpen && IsEmojiLogoPickerMode)
            _ = RefreshEmojiOptionPreviewsAsync();
    }

    private async Task RefreshEmojiOptionPreviewsAsync()
    {
        int refreshVersion = Interlocked.Increment(ref _emojiPreviewRefreshVersion);
        _areEmojiPreviewsStale = false;
        EmojiLogoStyle style = GetSelectedEmojiStyle();

        try
        {
            foreach (EmojiLogoOption option in EmojiOptions.ToList())
            {
                BitmapImage previewImage = await logoService.RenderEmojiPreviewAsync(option.Emoji, style, ForegroundColor, 96);

                if (refreshVersion != _emojiPreviewRefreshVersion)
                    return;

                option.PreviewImage = previewImage;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to render emoji previews: {ex.Message}");
            if (refreshVersion == _emojiPreviewRefreshVersion)
                _areEmojiPreviewsStale = true;
        }
    }

    partial void OnLogoSizePercentageChanged(double value)
    {
        if (!_isApplyingBrand)
        {
            SelectedBrand = null;
            debounceTimer.Stop();
            debounceTimer.Start();
        }
    }

    partial void OnLogoPaddingPixelsChanged(double value)
    {
        if (!_isApplyingBrand)
        {
            SelectedBrand = null;
            debounceTimer.Stop();
            debounceTimer.Start();
        }
    }

    public bool CanSaveImage => !string.IsNullOrWhiteSpace(UrlText);

    public bool HasRequestedCodes => RequestedCodeCount > 0;

    public bool CanLoadMorePreviews => LoadedPreviewCount < RequestedCodeCount;

    public bool IsLargeBatchPreview => RequestedCodeCount > LargeBatchThreshold;

    public bool IsBulkClipboardEnabled => HasRequestedCodes && !IsLargeBatchPreview && !IsBulkOperationRunning;

    public bool IsBulkClipboardDisabled => HasRequestedCodes && IsLargeBatchPreview;

    public string BulkClipboardRestrictionText => IsBulkClipboardDisabled
        ? "Main_BulkClipboardLimit".FormatLocalized(LargeBatchThreshold)
        : string.Empty;

    public string PreviewSummaryText
    {
        get
        {
            if (RequestedCodeCount == 0)
                return string.Empty;

            if (LoadedPreviewCount >= RequestedCodeCount)
            {
                return RequestedCodeCount == 1
                    ? "Main_PreviewSingle".GetLocalized()
                    : "Main_PreviewAll".FormatLocalized(RequestedCodeCount);
            }

            return "Main_PreviewPartial".FormatLocalized(LoadedPreviewCount, RequestedCodeCount);
        }
    }

    public string BulkOperationStatusText
    {
        get
        {
            if (!IsBulkOperationRunning || BulkOperationTotalItemCount == 0)
                return string.Empty;

            return "Main_BulkSaving".FormatLocalized(BulkOperationCompletedItemCount, BulkOperationTotalItemCount);
        }
    }

    partial void OnQrPaddingModulesChanged(double value)
    {
        debounceTimer.Stop();
        debounceTimer.Start();
    }

    partial void OnFramePresetChanged(QrFramePreset value)
    {
        debounceTimer.Stop();
        debounceTimer.Start();
    }

    partial void OnFrameTextChanged(string value)
    {
        debounceTimer.Stop();
        debounceTimer.Start();
    }

    partial void OnFrameTextSourceChanged(QrFrameTextSource value)
    {
        debounceTimer.Stop();
        debounceTimer.Start();
    }

    private bool UrlMatchesBrand(string url)
    {
        if (SelectedBrand is null)
            return false;
        if (SelectedBrand.UrlContent is null)
            return true;
        return url.StartsWith(SelectedBrand.UrlContent, StringComparison.OrdinalIgnoreCase);
    }

    partial void OnUrlTextChanged(string value)
    {
        commonBrandCodes.IntersectWith(EnumerateRequestedCodeTexts());

        if (!_isApplyingBrand && !UrlMatchesBrand(value))
            SelectedBrand = null;

        // Update max logo size when text changes (affects QR version/density)
        OnPropertyChanged(nameof(LogoSizeMaxPercentage));

        // Ensure current logo size doesn't exceed the new maximum
        if (LogoSizePercentage > LogoSizeMaxPercentage)
        {
            LogoSizePercentage = LogoSizeMaxPercentage;
        }

        if (!_isApplyingBrand)
        {
            debounceTimer.Stop();
            debounceTimer.Start();
        }

        if (AppLaunchCount >= 10 && !HasUsedBrandButton && string.IsNullOrWhiteSpace(value))
            ShowBrandButtonTeachingTip = false;
    }

    private readonly DispatcherTimer debounceTimer = new();

    private readonly DispatcherTimer placeholderTextTimer = new();

    public INavigationService NavigationService { get; }

    public ILocalSettingsService LocalSettingsService { get; }

    private readonly IBrandService brandService;
    private readonly IHistoryService historyService;
    private readonly ILogoService logoService;
    private readonly IQrExportService qrExportService;
    private readonly IPrintService printService;

    public MainViewModel(
        INavigationService navigationService,
        ILocalSettingsService localSettingsService,
        IBrandService brandService,
        IHistoryService historyService,
        ILogoService logoService,
        IQrExportService qrExportService,
        IPrintService printService)
    {
        debounceTimer.Interval = TimeSpan.FromMilliseconds(600);
        debounceTimer.Tick -= DebounceTimer_Tick;
        debounceTimer.Tick += DebounceTimer_Tick;

        copyInfoBarTimer.Interval = TimeSpan.FromSeconds(10);
        copyInfoBarTimer.Tick -= CopyInfoBarTimer_Tick;
        copyInfoBarTimer.Tick += CopyInfoBarTimer_Tick;

        placeholderTextTimer.Interval = TimeSpan.FromSeconds(6);
        placeholderTextTimer.Tick -= PlaceholderTextTimer_Tick;
        placeholderTextTimer.Tick += PlaceholderTextTimer_Tick;
        placeholderTextTimer.Start();

        NavigationService = navigationService;
        LocalSettingsService = localSettingsService;
        this.brandService = brandService;
        this.historyService = historyService;
        this.logoService = logoService;
        this.qrExportService = qrExportService;
        this.printService = printService;

        Clipboard.ContentChanged -= Clipboard_ContentChanged;
        Clipboard.ContentChanged += Clipboard_ContentChanged;

        HistoryItems.CollectionChanged += HistoryItems_CollectionChanged;
        BrandItems.CollectionChanged += BrandItems_CollectionChanged;

        WeakReferenceMessenger.Default.Register<RequestShowMessage>(this, OnRequestShowMessage);
        WeakReferenceMessenger.Default.Register<SaveHistoryMessage>(this, OnSaveHistoryMessage);
        WeakReferenceMessenger.Default.Register<RequestPaneChange>(this, OnRequestPaneChange);
        WeakReferenceMessenger.Default.Register<IgnoreAutoBrandMessage>(this, OnIgnoreAutoBrand);
        WeakReferenceMessenger.Default.Register<UseCommonBrandMessage>(this, OnUseCommonBrand);
    }

    private void BrandItems_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!_isLoadingBrandItems)
            RefreshBrandColorPickerListItems();
    }

    private void HistoryItems_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!_isLoadingHistoryItems)
            RefreshRecentColorPickerListItems();
    }

    private async Task LoadHistoryItemsAsync()
    {
        // Items arrive one at a time, so rebuild the color lists once at the end.
        _isLoadingHistoryItems = true;
        try
        {
            await historyService.LoadAsync(HistoryItems);
            _isHistoryLoaded = true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to load history: {ex}");
        }
        finally
        {
            _isLoadingHistoryItems = false;
        }

        RefreshRecentColorPickerListItems();

        // Force property change notification to refresh UI bindings after history loads
        OnPropertyChanged(nameof(HistoryItems));
    }

    private async Task LoadBrandItemsAsync()
    {
        _isLoadingBrandItems = true;
        try
        {
            await brandService.LoadAsync(BrandItems);
            _areBrandsLoaded = true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to load brands: {ex}");
        }
        finally
        {
            _isLoadingBrandItems = false;
        }

        _brandLogoCache.Clear();
        RefreshBrandColorPickerListItems();
        OnPropertyChanged(nameof(BrandItems));
    }

    private void RefreshBrandColorPickerListItems()
    {
        IReadOnlyList<ColorPickerListItem> brandColorItems = ColorPickerListBuilder.FromBrands(BrandItems);
        ColorPickerListBuilder.ReplaceItems(ForegroundBrandColorItems, brandColorItems);
        ColorPickerListBuilder.ReplaceItems(BackgroundBrandColorItems, brandColorItems);
    }

    private void RefreshRecentColorPickerListItems()
    {
        IReadOnlyList<ColorPickerListItem> recentColorItems = ColorPickerListBuilder.FromHistory(HistoryItems);
        ColorPickerListBuilder.ReplaceItems(ForegroundRecentColorItems, recentColorItems);
        ColorPickerListBuilder.ReplaceItems(BackgroundRecentColorItems, recentColorItems);
    }

    private void OnRequestPaneChange(object recipient, RequestPaneChange message)
    {
        switch (message.Pane)
        {
            case MainViewPanes.History:
                switch (message.RequestState)
                {
                    case PaneState.Open:
                        IsHistoryPaneOpen = true;
                        break;
                    case PaneState.Close:
                        IsFaqPaneOpen = false;
                        break;
                    default:
                        break;
                }
                break;
            case MainViewPanes.Faq:
                switch (message.RequestState)
                {
                    case PaneState.Open:
                        LastFaqRequest = message;
                        IsFaqPaneOpen = true;
                        break;
                    case PaneState.Close:
                        IsFaqPaneOpen = false;
                        break;
                    default:
                        break;
                }
                break;
            default:
                break;
        }
    }

    private async void OnSaveHistoryMessage(object recipient, SaveHistoryMessage message) => await SaveCurrentStateToHistory();

    private void OnIgnoreAutoBrand(object recipient, IgnoreAutoBrandMessage message)
    {
        if (message.Item.IsCommonBranded)
        {
            SetCommonBrandSelection(message.Item, false);
            return;
        }

        int itemIndex = QrCodeBitmaps.IndexOf(message.Item);
        if (itemIndex < 0 || itemIndex >= requestedQrCodes.Count)
            return;

        QrCodeBitmaps[itemIndex] = CreatePreviewItem(requestedQrCodes[itemIndex]);
    }

    private void OnUseCommonBrand(object recipient, UseCommonBrandMessage message)
    {
        SetCommonBrandSelection(message.Item, !message.Item.IsCommonBranded);
    }

    private void SetCommonBrandSelection(BarcodeImageItem item, bool useCommonBrand)
    {
        if (!QrCodeBitmaps.Contains(item))
            return;

        List<(int Index, BarcodeImageItem Preview)> replacements = [];
        try
        {
            for (int index = 0; index < QrCodeBitmaps.Count; index++)
            {
                if (requestedQrCodes[index].CodeAsText != item.CodeAsText)
                    continue;

                RequestedQrCodeItem requestedCode = requestedQrCodes[index] with { UseCommonBrand = useCommonBrand };
                replacements.Add((index, CreatePreviewItem(requestedCode)));
            }
        }
        catch (Exception ex)
        {
            foreach ((int _, BarcodeImageItem preview) in replacements)
                DisposeCommonBrandLogo(preview);

            Debug.WriteLine($"Failed to change the common brand for a QR Code: {ex}");
            SetCodeInfoBarTitle("Main_CommonBrandFailed".GetLocalized());
            CodeInfoBarMessage = "Main_CommonBrandFailedHelp".GetLocalized();
            CodeInfoBarSeverity = InfoBarSeverity.Error;
            ShowCodeInfoBar = true;
            return;
        }

        if (useCommonBrand)
            commonBrandCodes.Add(item.CodeAsText);
        else
            commonBrandCodes.Remove(item.CodeAsText);

        for (int index = 0; index < requestedQrCodes.Count; index++)
        {
            if (requestedQrCodes[index].CodeAsText == item.CodeAsText)
                requestedQrCodes[index] = requestedQrCodes[index] with { UseCommonBrand = useCommonBrand };
        }

        foreach ((int index, BarcodeImageItem preview) in replacements)
        {
            DisposeCommonBrandLogo(QrCodeBitmaps[index]);
            QrCodeBitmaps[index] = preview;
        }
    }

    private static void DisposeCommonBrandLogo(BarcodeImageItem item)
    {
        if (item.IsCommonBranded)
            item.LogoImage?.Dispose();
    }

    private void OnRequestShowMessage(object recipient, RequestShowMessage rsm)
    {
        CurrentRedirectorWarningDomain = string.Empty;
        CodeInfoBarMessage = rsm.Message;
        ShowCodeInfoBar = true;
        CodeInfoBarSeverity = rsm.Severity;
        SetCodeInfoBarTitle(rsm.Title);

        if (rsm.Severity == InfoBarSeverity.Success)
        {
            copyInfoBarTimer.Start();
        }
    }

    private async void Clipboard_ContentChanged(object? sender, object e) => await RefreshClipboardCapabilitiesAsync();

    private async Task RefreshClipboardCapabilitiesAsync()
    {
        try
        {
            DataPackageView clipboardData = Clipboard.GetContent();
            CanPasteText = clipboardData.Contains(StandardDataFormats.Text);
            CanPasteLogoImage = clipboardData.Contains(StandardDataFormats.Bitmap)
                || await logoService.ClipboardContainsSupportedLogoFileAsync(clipboardData);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to check clipboard: {ex.Message}");
            CanPasteText = false;
            CanPasteLogoImage = false;
        }
    }

    private async Task CheckBackgroundRemovalAvailability()
    {
        try
        {
            IsBackgroundRemovalAvailable = await BackgroundRemovalHelper.CheckIsSupportedAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Background removal check failed: {ex.Message}");
            IsBackgroundRemovalAvailable = false;
        }
    }

    private async Task CheckSpreadsheetImportAvailability()
    {
        try
        {
            IsSpreadsheetImportAvailable = await ExcelSpreadsheetHelper.CheckIsAvailableAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Spreadsheet import availability check failed: {ex.Message}");
            IsSpreadsheetImportAvailable = false;
        }
    }

    private void PlaceholderTextTimer_Tick(object? sender, object e)
    {
        Random random = new();
        PlaceholderText = "Main_InputExampleFormat".FormatLocalized(placeholdersList[random.Next(placeholdersList.Length)]);
    }

    private async void DebounceTimer_Tick(object? sender, object e)
    {
        debounceTimer.Stop();
        await RefreshRequestedCodesAsync();
    }

    private async Task RefreshRequestedCodesAsync()
    {
        ResetRequestedCodeState();

        if (string.IsNullOrWhiteSpace(UrlText))
            return;

        bool skippedAnyInvalidCodes = false;
        foreach (string text in EnumerateRequestedCodeTexts())
        {
            try
            {
                bool useCommonBrand = commonBrandCodes.Contains(text);
                _ = BarcodeHelpers.EncodeQrCode(text, useCommonBrand ? CommonBrandPreset.ErrorCorrection : SelectedOption.ErrorCorrectionLevel);
                requestedQrCodes.Add(new RequestedQrCodeItem(text, currentContentKind, multiLineCodeModeOverride, useCommonBrand));
            }
            catch (ZXing.WriterException)
            {
                skippedAnyInvalidCodes = true;
            }
        }

        RequestedCodeCount = requestedQrCodes.Count;

        if (RequestedCodeCount > 0)
        {
            await MaterializePreviewBatchAsync(Math.Min(PreviewBatchSize, RequestedCodeCount));
            if (AppLaunchCount >= 10 && !HasUsedBrandButton)
                ShowBrandButtonTeachingTip = true;
            ShowCodeInfoBar = false;
            CodeInfoBarSeverity = InfoBarSeverity.Informational;

            if (_pendingBrandUrlWarning is { } warning)
            {
                _pendingBrandUrlWarning = null;
                SetCodeInfoBarTitle(warning.Title);
                CodeInfoBarMessage = warning.Message;
                CodeInfoBarSeverity = InfoBarSeverity.Informational;
                ShowCodeInfoBar = true;
            }
        }

        if (skippedAnyInvalidCodes)
        {
            ShowCodeInfoBar = true;
            CodeInfoBarSeverity = InfoBarSeverity.Error;
            SetCodeInfoBarTitle("Main_GenerationFailed".GetLocalized());
            CodeInfoBarMessage = RequestedCodeCount == 0
                ? "Main_ContentTooLong".GetLocalized()
                : "Main_SomeContentTooLong".GetLocalized();
            CurrentRedirectorWarningDomain = string.Empty;
            return;
        }

        if (TryGetRedirectorWarning(out RedirectorUrlClassification redirectorWarning, out int unsafeRedirectorCount))
        {
            ShowKnownRedirectorWarning(redirectorWarning.Host, unsafeRedirectorCount);
        }
    }

    private void ResetRequestedCodeState()
    {
        foreach (BarcodeImageItem item in QrCodeBitmaps)
            DisposeCommonBrandLogo(item);

        QrCodeBitmaps.Clear();
        requestedQrCodes.Clear();
        RequestedCodeCount = 0;
        LoadedPreviewCount = 0;
        SavedFolderPath = string.Empty;
        CurrentRedirectorWarningDomain = string.Empty;
    }

    private bool TryGetRedirectorWarning(out RedirectorUrlClassification redirectorWarning, out int unsafeRedirectorCount)
    {
        redirectorWarning = RedirectorUrlClassification.None;
        unsafeRedirectorCount = 0;

        if (!WarnWhenLikelyRedirector)
            return false;

        foreach (RequestedQrCodeItem requestedQrCode in requestedQrCodes)
        {
            RedirectorUrlClassification classification = RedirectorWarningHelper.Classify(
                requestedQrCode.CodeAsText,
                SafeRedirectorDomains);

            if (!classification.ShouldWarn)
                continue;

            unsafeRedirectorCount++;
            if (redirectorWarning == RedirectorUrlClassification.None)
                redirectorWarning = classification;
        }

        return unsafeRedirectorCount > 0;
    }

    private void ShowKnownRedirectorWarning(string host, int unsafeRedirectorCount)
    {
        CurrentRedirectorWarningDomain = host;
        ShowCodeInfoBar = true;
        CodeInfoBarSeverity = InfoBarSeverity.Warning;
        CodeInfoBarTitle = "Redirector_Detected".GetLocalized();
        CodeInfoBarMessage = unsafeRedirectorCount > 1
            ? "Main_RedirectorBatchWarning".FormatLocalized(unsafeRedirectorCount, host)
            : "Main_RedirectorWarning".FormatLocalized(host);
    }

    private IEnumerable<string> EnumerateRequestedCodeTexts()
        => QrDocumentHelper.EnumerateTexts(UrlText, GetEffectiveMultiLineCodeMode());

    private async Task MaterializePreviewBatchAsync(int additionalCount)
    {
        if (additionalCount <= 0)
            return;

        if (UseAutoBrands)
            await PreloadBrandLogosAsync();

        int targetCount = Math.Min(RequestedCodeCount, LoadedPreviewCount + additionalCount);
        for (int index = LoadedPreviewCount; index < targetCount; index++)
        {
            BrandItem? matchedBrand = null;
            System.Drawing.Bitmap? brandLogo = null;
            string? brandLogoSvg = null;

            if (UseAutoBrands && !requestedQrCodes[index].UseCommonBrand)
            {
                matchedBrand = FindMatchingBrand(requestedQrCodes[index].CodeAsText);
                if (matchedBrand is not null && _brandLogoCache.TryGetValue(matchedBrand.Name, out (System.Drawing.Bitmap? Logo, string? Svg) cachedLogo))
                {
                    brandLogo = cachedLogo.Logo;
                    brandLogoSvg = cachedLogo.Svg;
                }
            }

            BarcodeImageItem previewItem = CreatePreviewItem(requestedQrCodes[index], matchedBrand, brandLogo, brandLogoSvg);
            QrCodeBitmaps.Add(previewItem);
        }

        LoadedPreviewCount = targetCount;
    }

    private BrandItem? FindMatchingBrand(string content)
        => BrandItems.FirstOrDefault(brand => !string.IsNullOrWhiteSpace(brand.UrlContent)
            && QrDocumentHelper.MatchesBrandUrl(content, brand.UrlContent));

    private static bool IsUrlLike(string line)
        => line.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        || line.StartsWith("ftp://", StringComparison.OrdinalIgnoreCase);

    private bool LineMatchesBrandUrl(string line, string brandUrl)
        => QrDocumentHelper.MatchesBrandUrl(line, brandUrl);

    private bool ApplyBrandUrlToExistingContent(BrandItem brand)
    {
        string brandUrl = brand.UrlContent!;
        string[] lines = UseSingleCodeForCurrentDocument
            ? [UrlText]
            : UrlText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

        if (lines.All(l => LineMatchesBrandUrl(l, brandUrl)))
            return false;

        List<string> nonUrlLines = [.. lines.Where(l => !IsUrlLike(l) && !LineMatchesBrandUrl(l, brandUrl))];
        List<string> mismatchedUrlLines = [.. lines.Where(l => IsUrlLike(l) && !LineMatchesBrandUrl(l, brandUrl))];

        bool warned = false;

        if (nonUrlLines.Count > 0)
        {
            switch (BrandUrlMissingBehavior)
            {
                case BrandUrlMissingBehavior.Warn:
                    _pendingBrandUrlWarning = (
                        "Main_BrandNonUrl".GetLocalized(),
                        "Main_BrandNonUrlHelp".GetLocalized());
                    warned = true;
                    break;
                case BrandUrlMissingBehavior.AutoPrepend:
                    string prefix = brandUrl.TrimEnd('/') + "/";
                    string prepended = string.Join("\r", lines.Select(l =>
                        !IsUrlLike(l) && !LineMatchesBrandUrl(l, brandUrl) ? prefix + l.TrimStart('/') : l));
                    ApplyDocumentText(prepended);
                    break;
            }
        }

        if (mismatchedUrlLines.Count > 0)
        {
            switch (BrandUrlMismatchBehavior)
            {
                case BrandUrlMismatchBehavior.Warn:
                    _pendingBrandUrlWarning = (
                        "Main_BrandUrlMismatch".GetLocalized(),
                        "Main_BrandUrlMismatchHelp".GetLocalized());
                    warned = true;
                    break;
                case BrandUrlMismatchBehavior.AutoFix:
                    string fixed_ = string.Join("\r", lines.Select(l =>
                        IsUrlLike(l) && !LineMatchesBrandUrl(l, brandUrl) ? brandUrl : l));
                    ApplyDocumentText(fixed_);
                    break;
            }
        }

        return warned;
    }

    public async void DismissBrandUrlWarningTip()
    {
        ShowBrandUrlWarningTip = false;
        HasSeenBrandUrlWarningTip = true;
        await LocalSettingsService.SaveSettingAsync(nameof(HasSeenBrandUrlWarningTip), true);
    }

    private async Task LoadLastRunVersionAsync()
    {
        LastRunVersion = await LocalSettingsService.ReadSettingAsync<string>(nameof(LastRunVersion));

        if (LastRunVersion is null)
        {
            // First run, or an upgrade from a build before version tracking existed. There is no
            // changelog to dismiss, so seed the setting now instead of waiting for a dismissal
            // that will never come and leaving the next update undetectable.
            await LocalSettingsService.SaveSettingAsync(nameof(LastRunVersion), AppVersionHelper.GetCurrentVersionString());
            return;
        }

        ShowChangelog = LastRunVersion != AppVersionHelper.GetCurrentVersionString();
    }

    /// <summary>
    /// Records the running version once the user has actually seen the changelog. Deferring the
    /// write means a crash before dismissal leaves the changelog pending for the next launch.
    /// </summary>
    [RelayCommand]
    private async Task DismissChangelog()
    {
        ShowChangelog = false;
        await LocalSettingsService.SaveSettingAsync(nameof(LastRunVersion), AppVersionHelper.GetCurrentVersionString());
    }

    private async Task PreloadBrandLogosAsync()
    {
        foreach (BrandItem brand in BrandItems.ToList())
        {
            if (_brandLogoCache.ContainsKey(brand.Name))
                continue;

            if (!string.IsNullOrWhiteSpace(brand.LogoImagePath) && File.Exists(brand.LogoImagePath))
            {
                try
                {
                    StorageFile file = await StorageFile.GetFileFromPathAsync(brand.LogoImagePath);
                    LogoImageResult result = await logoService.LoadFromStorageFileAsync(file);
                    _brandLogoCache[brand.Name] = (result.LogoImage, result.SvgContent);
                }
                catch
                {
                    _brandLogoCache[brand.Name] = (null, null);
                }
            }
            else if (!string.IsNullOrWhiteSpace(brand.LogoEmoji))
            {
                try
                {
                    Windows.UI.Color color = brand.Foreground ?? ForegroundColor;
                    EmojiLogoStyle style = brand.LogoEmojiStyle ?? EmojiLogoStyle.Monochrome;
                    LogoImageResult result = await logoService.CreateEmojiLogoAsync(brand.LogoEmoji, style, color);
                    _brandLogoCache[brand.Name] = (result.LogoImage, result.SvgContent);
                }
                catch
                {
                    _brandLogoCache[brand.Name] = (null, null);
                }
            }
            else
            {
                _brandLogoCache[brand.Name] = (null, null);
            }
        }
    }

    private BarcodeImageItem CreatePreviewItem(
        RequestedQrCodeItem requestedCode,
        BrandItem? brandOverride = null,
        System.Drawing.Bitmap? brandLogoOverride = null,
        string? brandLogoSvgOverride = null)
    {
        using QrRenderSettingsSnapshot? currentSettings = requestedCode.UseCommonBrand ? CreateRenderSettingsSnapshot() : null;
        using QrRenderSettingsSnapshot? commonSettings = currentSettings?.CreateCommonBrandOverride(requestedCode);
        Windows.UI.Color foreground = commonSettings?.ForegroundColor.ToWindowsUiColor() ?? brandOverride?.Foreground ?? ForegroundColor;
        Windows.UI.Color background = commonSettings?.BackgroundColor.ToWindowsUiColor() ?? brandOverride?.Background ?? BackgroundColor;

        ErrorCorrectionOptions errorCorrection = SelectedOption;
        if (brandOverride?.ErrorCorrectionLevelAsString is not null)
        {
            ErrorCorrectionOptions? match = ErrorCorrectionLevels
                .FirstOrDefault(x => x.ErrorCorrectionLevel.ToString() == brandOverride.ErrorCorrectionLevelAsString);
            if (match is not null)
                errorCorrection = match.Value;
        }

        bool brandHasLogo = brandOverride is not null
            && (brandOverride.LogoImagePath is not null || brandOverride.LogoEmoji is not null);
        ErrorCorrectionLevel errorCorrectionLevel = commonSettings?.ErrorCorrectionLevel ?? errorCorrection.ErrorCorrectionLevel;
        System.Drawing.Bitmap? logo = commonSettings?.LogoImage ?? (brandHasLogo ? brandLogoOverride : LogoImage);
        string? logoSvg = commonSettings?.LogoSvgContent ?? (brandHasLogo ? brandLogoSvgOverride : LogoSvgContent);
        double logoSize = commonSettings?.LogoSizePercentage ?? brandOverride?.LogoSizePercentage ?? LogoSizePercentage;
        double logoPadding = commonSettings?.LogoPaddingPixels ?? brandOverride?.LogoPaddingPixels ?? LogoPaddingPixels;

        QrFramePreset framePreset = FramePreset;
        QrCodeAppearance appearance = brandOverride?.Appearance ?? Appearance;
        double qrPaddingModules = brandOverride?.QrPaddingModules ?? QrPaddingModules;
        string? resolvedFrameText;
        if (brandOverride?.FramePreset.HasValue == true)
        {
            framePreset = brandOverride.FramePreset.Value;
            resolvedFrameText = LocalizedDisplay.FrameText(framePreset, brandOverride.FrameText);
        }
        else
        {
            resolvedFrameText = ResolveFrameText(requestedCode);
        }

        WriteableBitmap bitmap = BarcodeHelpers.GetQrCodeBitmapFromText(
            requestedCode.CodeAsText,
            errorCorrectionLevel,
            foreground.ToSystemDrawingColor(),
            background.ToSystemDrawingColor(),
            logo,
            logoSize,
            logoPadding,
            qrPaddingModules,
            framePreset,
            resolvedFrameText,
            appearance);
        BarcodeImageItem barcodeImageItem = new()
        {
            CodeAsBitmap = bitmap,
            CodeAsText = requestedCode.CodeAsText,
            IsAppShowingUrlWarnings = WarnWhenNotUrl,
            SizeTextVisible = (HideMinimumSizeText
                || logo != null
                || foreground.A < 255
                || background.A < 255
                || !BarcodeHelpers.IsSizeRecommendationAvailableForPadding(qrPaddingModules)
                || appearance.ModuleStyle != QrModuleStyle.Square
                || appearance.EyeStyle != QrEyeStyle.Square
                || framePreset != QrFramePreset.None)
                ? Visibility.Collapsed
                : Visibility.Visible,
            ErrorCorrection = errorCorrectionLevel,
            ForegroundColor = foreground,
            BackgroundColor = background,
            MaxSizeScaleFactor = MinSizeScanDistanceScaleFactor,
            QrPaddingModules = qrPaddingModules,
            LogoImage = commonSettings?.LogoImage is System.Drawing.Bitmap commonLogo ? new System.Drawing.Bitmap(commonLogo) : logo,
            LogoSizePercentage = logoSize,
            LogoPaddingPixels = logoPadding,
            LogoSvgContent = logoSvg,
            FramePreset = framePreset,
            FrameText = resolvedFrameText,
            Appearance = appearance,
            IsAutoBranded = brandOverride is not null,
            IsCommonBranded = requestedCode.UseCommonBrand,
            RecommendUsingBrandThemes = RecommendUsingBrandThemes,
        };

        double ratio = barcodeImageItem.ColorContrastRatio;
        Debug.WriteLine($"Contrast ratio: {ratio}");

        return barcodeImageItem;
    }

    private bool CanLoadMorePreviewBatch() => CanLoadMorePreviews;

    [RelayCommand(CanExecute = nameof(CanLoadMorePreviewBatch))]
    private async Task LoadMorePreviews()
    {
        await MaterializePreviewBatchAsync(PreviewBatchSize);
    }

    [RelayCommand]
    private async Task PasteTextIntoUrlText()
    {
        DataPackageView clipboardContent = Clipboard.GetContent();
        if (clipboardContent.Contains(StandardDataFormats.Text))
        {
            string text = await clipboardContent.GetTextAsync();
            if (!string.IsNullOrWhiteSpace(text))
            {
                text = text.Trim();
                ApplyDocumentText(text);
            }
        }
    }

    [RelayCommand]
    private async Task OpenUrlBuilder()
    {
        UrlBuilderDialog dialog = new(UrlText)
        {
            XamlRoot = App.MainWindow.Content.XamlRoot
        };

        ContentDialogResult result = await dialog.ShowThemedAsync();
        if (result == ContentDialogResult.Primary && dialog.ResultText is not null)
            ApplyDocumentText(dialog.ResultText);
    }

    [RelayCommand]
    private async Task OpenVCardBuilder()
    {
        VCardBuilderDialog dialog = new(UrlText)
        {
            XamlRoot = App.MainWindow.Content.XamlRoot
        };

        ContentDialogResult result = await dialog.ShowThemedAsync();
        if (result == ContentDialogResult.Primary && dialog.ResultText is not null)
        {
            ApplyDocumentText(
                dialog.ResultText,
                QrContentKind.VCard,
                MultiLineCodeMode.MultilineOneCode);
        }
    }

    [RelayCommand]
    private async Task OpenWifiBuilder()
    {
        WifiBuilderDialog dialog = new(UrlText)
        {
            XamlRoot = App.MainWindow.Content.XamlRoot
        };

        ContentDialogResult result = await dialog.ShowThemedAsync();
        if (result == ContentDialogResult.Primary && dialog.ResultText is not null)
        {
            ApplyDocumentText(
                dialog.ResultText,
                QrContentKind.WiFi,
                MultiLineCodeMode.MultilineOneCode);
        }
    }

    [RelayCommand]
    private async Task OpenEmailBuilder()
    {
        EmailBuilderDialog dialog = new(UrlText)
        {
            XamlRoot = App.MainWindow.Content.XamlRoot
        };

        ContentDialogResult result = await dialog.ShowThemedAsync();
        if (result == ContentDialogResult.Primary && dialog.ResultText is not null)
            ApplyDocumentText(dialog.ResultText, QrContentKind.Email);
    }

    [RelayCommand]
    private async Task OpenGenerateIdsDialog()
    {
        GenerateIdsDialog dialog = new()
        {
            XamlRoot = App.MainWindow.Content.XamlRoot
        };

        ContentDialogResult result = await dialog.ShowThemedAsync();
        if (result == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(dialog.ResultText))
            AppendDocumentText(dialog.ResultText);
    }

    [RelayCommand]
    private async Task SetVCardSingleCodeDefault(bool isEnabled)
    {
        multiLineCodeModeOverride = isEnabled
            ? MultiLineCodeMode.MultilineOneCode
            : null;
        UseSingleCodeForVCardByDefault = isEnabled;
        await LocalSettingsService.SaveSettingAsync(nameof(UseSingleCodeForVCardByDefault), isEnabled);
        OnPropertyChanged(nameof(UseSingleCodeForCurrentDocument));
        RefreshCodesFromMultiLineOptionChange();
    }

    [RelayCommand]
    private async Task ToggleSaveBothButtonVisibility()
    {
        ShowSaveBothButton = !ShowSaveBothButton;
        await LocalSettingsService.SaveSettingAsync(nameof(ShowSaveBothButton), ShowSaveBothButton);
    }

    [RelayCommand]
    private async Task TogglePrintButtonVisibility()
    {
        ShowPrintButton = !ShowPrintButton;
        await LocalSettingsService.SaveSettingAsync(nameof(ShowPrintButton), ShowPrintButton);
    }

    [RelayCommand]
    private async Task ToggleZipSaveOptionsVisibility()
    {
        ShowZipSaveOptions = !ShowZipSaveOptions;
        await LocalSettingsService.SaveSettingAsync(nameof(ShowZipSaveOptions), ShowZipSaveOptions);
    }

    [RelayCommand]
    private async Task MarkAddButtonUsed()
    {
        HasUsedAddButton = true;
        ShowAddButtonTeachingTip = false;
        await LocalSettingsService.SaveSettingAsync(nameof(HasUsedAddButton), true);
    }

    [RelayCommand]
    private async Task MarkHistoryButtonUsed()
    {
        HasUsedHistoryButton = true;
        ShowHistoryButtonTeachingTip = false;
        await LocalSettingsService.SaveSettingAsync(nameof(HasUsedHistoryButton), true);
    }

    [RelayCommand]
    private async Task MarkBrandButtonUsed()
    {
        HasUsedBrandButton = true;
        ShowBrandButtonTeachingTip = false;
        await LocalSettingsService.SaveSettingAsync(nameof(HasUsedBrandButton), true);
    }

    [RelayCommand]
    private async Task PasteLogoFromClipboard()
    {
        try
        {
            DataPackageView clipboardData = Clipboard.GetContent();

            if (clipboardData.Contains(StandardDataFormats.StorageItems))
            {
                IReadOnlyList<IStorageItem> clipboardItems = await clipboardData.GetStorageItemsAsync();
                StorageFile? imageFile = clipboardItems.OfType<StorageFile>().FirstOrDefault(logoService.IsSupportedLogoFile);

                if (imageFile is not null)
                {
                    await LoadLogoFromStorageFileAsync(imageFile);
                    return;
                }
            }

            if (clipboardData.Contains(StandardDataFormats.Bitmap))
            {
                RandomAccessStreamReference bitmapStreamReference = await clipboardData.GetBitmapAsync();
                using IRandomAccessStreamWithContentType stream = await bitmapStreamReference.OpenReadAsync();
                await LoadRasterLogoFromStreamAsync(stream, null);
                await SaveLogoImageToDisk();
                return;
            }

            ShowLogoLoadFailure("Main_ClipboardNoImage".GetLocalized());
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to paste logo image: {ex.Message}");
            ShowLogoLoadFailure("Main_ClipboardLogoFailed".GetLocalized());
        }
    }

    [RelayCommand]
    private async Task OpenTextFile()
    {
        FileOpenPicker picker = new()
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
        };
        picker.FileTypeFilter.Add(".txt");
        picker.FileTypeFilter.Add(".csv");
        picker.FileTypeFilter.Add("*");

        InitializeWithWindow.Initialize(picker, App.MainWindow.GetWindowHandle());

        StorageFile? file = await picker.PickSingleFileAsync();
        if (file is null)
            return;

        try
        {
            string text = await FileIO.ReadTextAsync(file);
            if (!string.IsNullOrWhiteSpace(text))
                AppendDocumentText(text);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to read text file: {ex.Message}");
            CodeInfoBarMessage = "Main_FileReadFailedHelp".GetLocalized();
            SetCodeInfoBarTitle("Main_FileReadFailed".GetLocalized());
            CodeInfoBarSeverity = InfoBarSeverity.Error;
            ShowCodeInfoBar = true;
        }
    }

    [RelayCommand]
    private async Task OpenSpreadsheetFile()
    {
        FileOpenPicker picker = new()
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
        };
        picker.FileTypeFilter.Add(".csv");
        picker.FileTypeFilter.Add(".tsv");
        if (IsSpreadsheetImportAvailable)
        {
            picker.FileTypeFilter.Add(".xlsx");
            picker.FileTypeFilter.Add(".xls");
        }

        InitializeWithWindow.Initialize(picker, App.MainWindow.GetWindowHandle());

        StorageFile? file = await picker.PickSingleFileAsync();
        if (file is null)
            return;

        SpreadsheetReadResult spreadsheet;
        try
        {
            spreadsheet = await ExcelSpreadsheetHelper.ReadAsync(file.Path);
        }
        catch (InvalidOperationException ex) when (!IsSpreadsheetImportAvailable)
        {
            Debug.WriteLine($"Excel workbook import unavailable: {ex.Message}");
            CodeInfoBarMessage = "Main_ExcelUnavailableHelp".GetLocalized();
            SetCodeInfoBarTitle("Main_ExcelUnavailable".GetLocalized());
            CodeInfoBarSeverity = InfoBarSeverity.Warning;
            ShowCodeInfoBar = true;
            return;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to read spreadsheet file: {ex.Message}");
            CodeInfoBarMessage = "Main_FileReadFailedHelp".GetLocalized();
            SetCodeInfoBarTitle("Main_SpreadsheetReadFailed".GetLocalized());
            CodeInfoBarSeverity = InfoBarSeverity.Error;
            ShowCodeInfoBar = true;
            return;
        }

        if (spreadsheet.Rows.Count == 0)
        {
            CodeInfoBarMessage = "Main_NoSpreadsheetDataHelp".GetLocalized();
            SetCodeInfoBarTitle("Main_NoSpreadsheetData".GetLocalized());
            CodeInfoBarSeverity = InfoBarSeverity.Warning;
            ShowCodeInfoBar = true;
            return;
        }

        NavigationService.NavigateTo(
            typeof(SpreadsheetImportViewModel).FullName!,
            new SpreadsheetImportNavigationData
            {
                ReturnState = CreateCurrentStateHistoryItem(),
                Rows = spreadsheet.Rows,
                SourceFileName = file.Name,
                SourceFilePath = file.Path,
            });
    }

    private RequestedQrCodeItem[] GetRequestedCodeSnapshot() => [.. requestedQrCodes];

    private bool CanRunBulkSaveOperation() => RequestedCodeCount > 0 && !IsBulkOperationRunning;

    private bool CanRunBulkClipboardOperation() => RequestedCodeCount > 0 && !IsBulkOperationRunning && !IsLargeBatchPreview;

    private QrRenderSettingsSnapshot CreateRenderSettingsSnapshot()
    {
        return QrRenderSettingsSnapshot.Create(
            SelectedOption.ErrorCorrectionLevel,
            ForegroundColor.ToSystemDrawingColor(),
            BackgroundColor.ToSystemDrawingColor(),
            LogoImage,
            LogoSizePercentage,
            LogoPaddingPixels,
            LogoSvgContent,
            QrPaddingModules,
            FramePreset,
            FrameTextSource,
            LocalizedDisplay.FrameText(FramePreset, FrameText),
            Appearance);
    }

    private string? ResolveFrameText(RequestedQrCodeItem requestedCode)
    {
        return QrFrameTextResolver.Resolve(
            FramePreset,
            FrameTextSource,
            LocalizedDisplay.FrameText(FramePreset, FrameText),
            requestedCode.CodeAsText,
            requestedCode.ContentKind,
            requestedCode.MultiLineCodeModeOverride);
    }

    private void ShowClipboardDisabledInfoBar()
    {
        SetCodeInfoBarTitle("Main_BulkClipboardDisabled".GetLocalized());
        CodeInfoBarMessage = BulkClipboardRestrictionText;
        CodeInfoBarSeverity = InfoBarSeverity.Informational;
        ShowCodeInfoBar = true;
    }

    private void ShowClipboardCopyFailureInfoBar(string message)
    {
        CodeInfoBarMessage = message;
        ShowCodeInfoBar = true;
        CodeInfoBarSeverity = InfoBarSeverity.Error;
        SetCodeInfoBarTitle("Main_CopyFailed".GetLocalized());
    }

    private void ShowBulkOperationFailureInfoBar(string title, string message)
    {
        CodeInfoBarMessage = message;
        ShowCodeInfoBar = true;
        CodeInfoBarSeverity = InfoBarSeverity.Error;
        SetCodeInfoBarTitle(title);
    }

    private void ShowClipboardCopySuccessInfoBar(string title)
    {
        CodeInfoBarMessage = string.Empty;
        ShowCodeInfoBar = true;
        CodeInfoBarSeverity = InfoBarSeverity.Success;
        SetCodeInfoBarTitle(title);
        copyInfoBarTimer.Start();
    }

    [RelayCommand(CanExecute = nameof(CanRunBulkClipboardOperation))]
    private async Task CopyPngToClipboard()
    {
        if (IsBulkClipboardDisabled)
        {
            ShowClipboardDisabledInfoBar();
            return;
        }

        RequestedQrCodeItem[] requestedCodes = GetRequestedCodeSnapshot();
        if (requestedCodes.Length == 0)
            return;

        await SaveCurrentStateToHistory();

        try
        {
            StorageFolder folder = ApplicationData.Current.LocalCacheFolder;
            using QrRenderSettingsSnapshot renderSettings = CreateRenderSettingsSnapshot();
            IReadOnlyList<StorageFile> files = await qrExportService.CreateFilesAsync(folder, requestedCodes, renderSettings, FileKind.PNG);

            if (files.Count == 0)
            {
                ShowClipboardCopyFailureInfoBar("Main_NothingToCopy".GetLocalized());
                return;
            }

            ClipboardDataHelper.SetFiles(files, files.Count == 1 ? files[0] : null);

            ShowClipboardCopySuccessInfoBar(
                requestedCodes.Length == 1
                    ? "Main_PngCopied".GetLocalized()
                    : "Main_PngsCopied".FormatLocalized(requestedCodes.Length));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to copy PNG QR Codes to the clipboard: {ex.Message}");
            ShowClipboardCopyFailureInfoBar("Main_PngClipboardFailed".GetLocalized());
        }
    }

    [RelayCommand(CanExecute = nameof(CanRunBulkClipboardOperation))]
    private async Task CopySvgToClipboard()
    {
        if (IsBulkClipboardDisabled)
        {
            ShowClipboardDisabledInfoBar();
            return;
        }

        RequestedQrCodeItem[] requestedCodes = GetRequestedCodeSnapshot();
        if (requestedCodes.Length == 0)
            return;

        await SaveCurrentStateToHistory();

        try
        {
            StorageFolder folder = ApplicationData.Current.LocalCacheFolder;
            using QrRenderSettingsSnapshot renderSettings = CreateRenderSettingsSnapshot();
            IReadOnlyList<StorageFile> files = await qrExportService.CreateFilesAsync(folder, requestedCodes, renderSettings, FileKind.SVG);

            if (files.Count == 0)
            {
                ShowClipboardCopyFailureInfoBar("Main_NothingToCopy".GetLocalized());
                return;
            }

            ClipboardDataHelper.SetFiles(files);

            ShowClipboardCopySuccessInfoBar(
                requestedCodes.Length == 1
                    ? "Main_SvgCopied".GetLocalized()
                    : "Main_SvgsCopied".FormatLocalized(requestedCodes.Length));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to copy SVG QR Codes to the clipboard: {ex.Message}");
            ShowClipboardCopyFailureInfoBar("Main_SvgClipboardFailed".GetLocalized());
        }
    }

    [RelayCommand(CanExecute = nameof(CanRunBulkClipboardOperation))]
    private async Task CopySvgTextToClipboard()
    {
        if (IsBulkClipboardDisabled)
        {
            ShowClipboardDisabledInfoBar();
            return;
        }

        RequestedQrCodeItem[] requestedCodes = GetRequestedCodeSnapshot();
        if (requestedCodes.Length == 0)
            return;

        await SaveCurrentStateToHistory();

        try
        {
            using QrRenderSettingsSnapshot renderSettings = CreateRenderSettingsSnapshot();
            IReadOnlyList<string> textStrings = await qrExportService.RenderSvgTextsAsync(requestedCodes, renderSettings);

            if (textStrings.Count == 0)
            {
                ShowClipboardCopyFailureInfoBar("Main_NothingToCopy".GetLocalized());
                return;
            }

            DataPackage dataPackage = new();
            dataPackage.SetText(string.Join(Environment.NewLine, textStrings));
            Clipboard.SetContentWithOptions(dataPackage, new ClipboardContentOptions() { IsAllowedInHistory = true });

            ShowClipboardCopySuccessInfoBar(
                textStrings.Count == 1
                    ? "Main_SvgCopied".GetLocalized()
                    : "Main_SvgTextsCopied".FormatLocalized(textStrings.Count));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to copy SVG text QR Codes to the clipboard: {ex.Message}");
            ShowClipboardCopyFailureInfoBar("Main_SvgTextClipboardFailed".GetLocalized());
        }
    }

    private void CopyInfoBarTimer_Tick(object? sender, object e)
    {
        copyInfoBarTimer.Stop();
        CodeInfoBarMessage = string.Empty;
        SavedFolderPath = string.Empty;
        ShowCodeInfoBar = false;
        CodeInfoBarSeverity = InfoBarSeverity.Informational;
        SetCodeInfoBarTitle("Main_CopyStatusTitle".GetLocalized());
    }

    [RelayCommand]
    private async Task OpenSavedFolder()
    {
        if (string.IsNullOrWhiteSpace(SavedFolderPath))
            return;

        await Windows.System.Launcher.LaunchFolderPathAsync(SavedFolderPath);
    }

    [RelayCommand]
    private void ToggleFaqPaneOpen() => IsFaqPaneOpen = !IsFaqPaneOpen;

    [RelayCommand]
    private void ToggleHistoryPaneOpen() => IsHistoryPaneOpen = !IsHistoryPaneOpen;

    [RelayCommand]
    private void SelectErrorCorrectionLevel(ErrorCorrectionOptions option) => SelectedOption = option;

    [RelayCommand]
    private async Task SetForegroundAsDefaultAsync()
        => await LocalSettingsService.SaveSettingAsync("DefaultForegroundColor", ColorToHex(ForegroundColor));

    [RelayCommand]
    private async Task SetBackgroundAsDefaultAsync()
        => await LocalSettingsService.SaveSettingAsync("DefaultBackgroundColor", ColorToHex(BackgroundColor));

    [RelayCommand]
    private async Task SetErrorCorrectionAsDefaultAsync()
        => await LocalSettingsService.SaveSettingAsync("DefaultErrorCorrection", SelectedOption.ErrorCorrectionLevel.ToString());

    [RelayCommand]
    private async Task SetFrameAsDefaultAsync()
    {
        await LocalSettingsService.SaveSettingAsync("DefaultFramePreset", FramePreset);
        await LocalSettingsService.SaveSettingAsync("DefaultFrameTextSource", FrameTextSource);
        await LocalSettingsService.SaveSettingAsync("DefaultFrameText", FrameText);
        await LocalSettingsService.SaveSettingAsync("DefaultAppearance", Appearance);
        await LocalSettingsService.SaveSettingAsync("DefaultDesignPadding", QrPaddingModules);
        await SetForegroundAsDefaultAsync();
        await SetBackgroundAsDefaultAsync();
    }

    private static string ColorToHex(Windows.UI.Color c)
        => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

    private static Windows.UI.Color HexToColor(string hex)
    {
        hex = hex.TrimStart('#');
        return Windows.UI.Color.FromArgb(
            Convert.ToByte(hex[0..2], 16),
            Convert.ToByte(hex[2..4], 16),
            Convert.ToByte(hex[4..6], 16),
            Convert.ToByte(hex[6..8], 16));
    }

    [RelayCommand]
    private void SelectFramePreset(QrFramePresetOption option)
    {
        string normalizedFrameText = FrameText.Trim();
        string currentDefaultText = LocalizedDisplay.FrameOption(FramePreset).DefaultText;
        bool shouldReplaceFrameText = string.IsNullOrWhiteSpace(normalizedFrameText)
            || (FramePreset != QrFramePreset.None && string.Equals(normalizedFrameText, currentDefaultText, StringComparison.Ordinal));

        FramePreset = option.Preset;
        if (option.Preset is QrFramePreset.SpeechBubble or QrFramePreset.Ticket or QrFramePreset.Sticker
            or QrFramePreset.ScallopedBadge or QrFramePreset.Polaroid or QrFramePreset.Burst)
            QrPaddingModules = Math.Max(4, QrPaddingModules);

        if (option.Preset != QrFramePreset.None && shouldReplaceFrameText)
            FrameText = option.DefaultText;
    }

    [RelayCommand]
    private async Task CreateNewBrand()
    {
        if (string.IsNullOrWhiteSpace(NewBrandName))
            return;

        await _brandLoadTask;
        if (!_areBrandsLoaded)
            return;

        string? logoPath = IncludeCenterImage && LogoImage != null
            ? (GetCurrentLogoPath() ?? await SaveLogoImageToDisk())
            : null;

        BrandItem brand = QrCodeDesignStateMapper.ToBrandItem(
            CreateCurrentDesignState(logoPath),
            NewBrandName,
            new BrandCreationOptions
            {
                IncludeForeground = IncludeForeground,
                IncludeBackground = IncludeBackground,
                IncludeUrl = IncludeUrl,
                IncludeCenterImage = IncludeCenterImage,
                IncludeErrorCorrection = IncludeErrorCorrection,
                IncludeFrame = IncludeFrame,
            });

        await brandService.AddOrReplaceAndSaveAsync(BrandItems, brand);
        _brandLogoCache.Clear();
        NewBrandName = string.Empty;
        IsNewBrandFormVisible = false;

        WeakReferenceMessenger.Default.Send(
            new RequestShowMessage("Main_BrandSaved".GetLocalized(), "Main_BrandSavedDetail".FormatLocalized(brand.Name), InfoBarSeverity.Success));
    }

    [RelayCommand]
    private async Task ApplyBrand(BrandItem? brand)
    {
        if (brand is null)
            return;

        _isApplyingBrand = true;
        try
        {
            if (brand.Foreground.HasValue)
                ForegroundColor = brand.Foreground.Value;

            if (brand.Background.HasValue)
                BackgroundColor = brand.Background.Value;

            if (brand.UrlContent is not null)
            {
                if (string.IsNullOrWhiteSpace(UrlText))
                {
                    ApplyDocumentText(brand.UrlContent, brand.ContentKind, brand.MultiLineCodeModeOverride);
                }
                else if (currentContentKind == QrContentKind.PlainText)
                {
                    bool warned = ApplyBrandUrlToExistingContent(brand);
                    if (warned && !HasSeenBrandUrlWarningTip)
                        ShowBrandUrlWarningTip = true;
                }
                // VCard/WiFi/Email — skip silently
            }

            if (brand.ErrorCorrectionLevelAsString is not null)
            {
                ErrorCorrectionOptions? match = ErrorCorrectionLevels
                    .FirstOrDefault(x => x.ErrorCorrectionLevel.ToString() == brand.ErrorCorrectionLevelAsString);
                if (match is not null)
                    SelectedOption = match.Value;
            }

            if (brand.LogoImagePath is not null || brand.LogoEmoji is not null)
                await RestoreLogoAsync(brand.LogoImagePath, brand.LogoEmoji, brand.LogoEmojiStyle, clearWhenMissing: false);

            if (brand.LogoSizePercentage.HasValue)
                LogoSizePercentage = brand.LogoSizePercentage.Value;

            if (brand.LogoPaddingPixels.HasValue)
                LogoPaddingPixels = brand.LogoPaddingPixels.Value;

            if (brand.FramePreset.HasValue)
            {
                FramePreset = brand.FramePreset.Value;
                FrameTextSource = brand.FrameTextSource;
                FrameText = LocalizedDisplay.FrameText(brand.FramePreset.Value, brand.FrameText)?.Trim() ?? string.Empty;
            }

            if (brand.Appearance is not null)
                Appearance = brand.Appearance;

            if (brand.QrPaddingModules.HasValue)
                QrPaddingModules = brand.QrPaddingModules.Value;

            SelectedBrand = brand;
        }
        finally
        {
            _isApplyingBrand = false;
            debounceTimer.Stop();
            debounceTimer.Start();
        }
    }

    [RelayCommand]
    private void ApplyBrandForeground(BrandItem? brand)
    {
        if (brand?.Foreground is not null)
            ForegroundColor = brand.Foreground.Value;
    }

    [RelayCommand]
    private void ApplyBrandBackground(BrandItem? brand)
    {
        if (brand?.Background is not null)
            BackgroundColor = brand.Background.Value;
    }

    [RelayCommand]
    private async Task DeleteBrand(BrandItem? brand)
    {
        if (brand is null)
            return;

        await brandService.DeleteAndSaveAsync(BrandItems, brand);
        _brandLogoCache.Remove(brand.Name);

        if (SelectedBrand is not null && SelectedBrand.Equals(brand))
            SelectedBrand = null;
    }

    [RelayCommand]
    private async Task SetDefaultBrand(BrandItem? brand)
    {
        if (brand is null)
            return;

        await brandService.SetDefaultAndSaveAsync(BrandItems, brand);
    }

    [RelayCommand]
    private async Task EditBrand(BrandItem? brand)
    {
        if (brand is null)
            return;

        Controls.BrandEditDialog dialog = new(brand)
        {
            XamlRoot = App.MainWindow.Content.XamlRoot
        };

        ContentDialogResult result = await dialog.ShowThemedAsync();

        if (result != ContentDialogResult.Primary || dialog.EditedItem is null)
            return;

        BrandItem edited = dialog.EditedItem;
        bool replaced = await brandService.ReplaceAndSaveAsync(BrandItems, brand, edited);
        if (!replaced)
            return;
        _brandLogoCache.Remove(brand.Name);
        _brandLogoCache.Remove(edited.Name);

        if (SelectedBrand is not null && SelectedBrand.Equals(brand))
            SelectedBrand = edited;

        WeakReferenceMessenger.Default.Send(
            new RequestShowMessage("Main_BrandUpdated".GetLocalized(), "Main_BrandUpdatedDetail".FormatLocalized(edited.Name), InfoBarSeverity.Success));
    }

    [RelayCommand(CanExecute = nameof(CanRunBulkSaveOperation))]
    private async Task Print()
    {
        RequestedQrCodeItem[] requestedCodes = GetRequestedCodeSnapshot();
        if (requestedCodes.Length == 0)
            return;

        PrintJobSettings initialSettings = new PrintJobSettings()
        {
            CodesPerPage = await LocalSettingsService.ReadSettingAsync<int?>("PrintCodesPerPage") ?? PrintJobSettings.DefaultCodesPerPage,
            PageType = await LocalSettingsService.ReadSettingAsync<PrintPageType?>("PrintPageType") ?? PrintPageTypeHelper.GetRegionalDefault(),
            PageLayout = await LocalSettingsService.ReadSettingAsync<PrintPageLayout?>("PrintPageLayout") ?? PrintJobSettings.DefaultPageLayout,
            MarginMm = await LocalSettingsService.ReadSettingAsync<double?>("PrintMarginMm") ?? PrintJobSettings.DefaultMarginMm,
            CodeSizeMm = await LocalSettingsService.ReadSettingAsync<double?>("PrintCodeSizeMm") ?? PrintJobSettings.DefaultCodeSizeMm,
            SpacingMm = await LocalSettingsService.ReadSettingAsync<double?>("PrintSpacingMm") ?? PrintJobSettings.DefaultSpacingMm,
            ShowLabels = await LocalSettingsService.ReadSettingAsync<bool?>("PrintShowLabels") ?? PrintJobSettings.DefaultShowLabels,
            FitAsManyAsPossible = await LocalSettingsService.ReadSettingAsync<bool?>("PrintFitAsManyAsPossible") ?? PrintJobSettings.DefaultFitAsManyAsPossible,
        }.Normalize();

        using QrRenderSettingsSnapshot renderSettings = CreateRenderSettingsSnapshot();

        Controls.PrintSettingsDialog dialog = new(printService, requestedCodes, renderSettings, initialSettings)
        {
            XamlRoot = App.MainWindow.Content.XamlRoot,
        };

        ContentDialogResult result = await dialog.ShowThemedAsync();
        if (result != ContentDialogResult.Primary)
            return;

        PrintJobSettings settings = dialog.ResultSettings;
        await LocalSettingsService.SaveSettingAsync("PrintCodesPerPage", settings.CodesPerPage);
        await LocalSettingsService.SaveSettingAsync("PrintPageType", settings.PageType);
        await LocalSettingsService.SaveSettingAsync("PrintPageLayout", settings.PageLayout);
        await LocalSettingsService.SaveSettingAsync("PrintMarginMm", settings.MarginMm);
        await LocalSettingsService.SaveSettingAsync("PrintCodeSizeMm", settings.CodeSizeMm);
        await LocalSettingsService.SaveSettingAsync("PrintSpacingMm", settings.SpacingMm);
        await LocalSettingsService.SaveSettingAsync("PrintShowLabels", settings.ShowLabels);
        await LocalSettingsService.SaveSettingAsync("PrintFitAsManyAsPossible", settings.FitAsManyAsPossible);
    }

    [RelayCommand]
    private void OpenFile()
    {
        string decodingPageKey = typeof(DecodingViewModel).FullName!;
        NavigationService.NavigateTo(decodingPageKey,
            NavigationService.GetSavedPageState(decodingPageKey) ?? CreateCurrentStateHistoryItem());
    }

    [RelayCommand]
    private void GoToSettings() =>
        // Pass the current state plus any secondary-page back target
        // so settings can return to the same Main page context.
        NavigationService.NavigateTo(typeof(SettingsViewModel).FullName!, CreateMainNavigationParameter());

    [RelayCommand]
    private void GoBack()
    {
        if (backNavigationState is null)
        {
            if (NavigationService.CanGoBack)
                NavigationService.GoBack();

            return;
        }

        NavigationRestoreState restoreState = CreateUpdatedBackNavigationState() ?? backNavigationState;
        NavigationService.NavigateTo(restoreState.PageKey, restoreState.Parameter);
    }

    public void NavigateBack() => GoBack();

    [RelayCommand]
    private async Task MarkRedirectorDomainSafe()
    {
        if (string.IsNullOrWhiteSpace(CurrentRedirectorWarningDomain))
            return;

        List<string> safeDomains = [.. SafeRedirectorDomains, CurrentRedirectorWarningDomain];
        SafeRedirectorDomains = RedirectorWarningHelper.NormalizeHosts(safeDomains);
        await RedirectorWarningSettingsHelper.SaveSafeDomainsAsync(LocalSettingsService, SafeRedirectorDomains);
        await RefreshRequestedCodesAsync();
    }

    private HistoryItem CreateCurrentStateHistoryItem()
    {
        return QrCodeDesignStateMapper.ToHistoryItem(CreateCurrentDesignState(LogoImage != null ? GetCurrentLogoPath() : null));
    }

    private MainNavigationParameter CreateMainNavigationParameter()
    {
        return new MainNavigationParameter
        {
            Parameter = CreateNavigationState(),
            BackNavigationState = CreateUpdatedBackNavigationState(),
        };
    }

    private NavigationRestoreState? CreateUpdatedBackNavigationState()
    {
        if (backNavigationState is null)
            return null;

        if (backNavigationState.PageKey == typeof(DecodingViewModel).FullName!
            && backNavigationState.Parameter is DecodingNavigationState decodingNavigationState)
        {
            return new NavigationRestoreState
            {
                PageKey = backNavigationState.PageKey,
                Parameter = decodingNavigationState.WithNavigationHistoryItem(CreateCurrentStateHistoryItem()),
            };
        }

        return backNavigationState;
    }

    public object? CreateNavigationState() => isNavigationLoading
        ? loadingNavigationParameter
        : CreateCurrentStateHistoryItem();

    private string? GetCurrentLogoPath() => CurrentLogoPath;

    [RelayCommand(CanExecute = nameof(CanRunBulkSaveOperation))]
    private async Task SavePng()
    {
        RequestedQrCodeItem[] requestedCodes = GetRequestedCodeSnapshot();
        if (requestedCodes.Length == 0)
            return;

        await SaveCurrentStateToHistory();

        string? savedFolder = await SaveAllFiles(requestedCodes, null, FileKind.PNG);

        if (savedFolder is null)
            return;

        ShowSaveSuccessInfoBar(
            requestedCodes.Length == 1 ? "Main_PngSaved".GetLocalized() : "Main_PngsSaved".FormatLocalized(requestedCodes.Length),
            savedFolder);
    }

    [RelayCommand(CanExecute = nameof(CanRunBulkSaveOperation))]
    private async Task SaveSvg()
    {
        RequestedQrCodeItem[] requestedCodes = GetRequestedCodeSnapshot();
        if (requestedCodes.Length == 0)
            return;

        await SaveCurrentStateToHistory();

        string? savedFolder = await SaveAllFiles(requestedCodes, null, FileKind.SVG);

        if (savedFolder is null)
            return;

        ShowSaveSuccessInfoBar(
            requestedCodes.Length == 1 ? "Main_SvgSaved".GetLocalized() : "Main_SvgsSaved".FormatLocalized(requestedCodes.Length),
            savedFolder);
    }

    [RelayCommand(CanExecute = nameof(CanRunBulkSaveOperation))]
    private async Task SavePngAsZip()
    {
        RequestedQrCodeItem[] requestedCodes = GetRequestedCodeSnapshot();
        if (requestedCodes.Length == 0)
            return;

        await SaveCurrentStateToHistory();

        bool saved = await SaveAllFilesAsZip(requestedCodes, FileKind.PNG);
        if (!saved)
            return;

        CodeInfoBarMessage = string.Empty;
        ShowCodeInfoBar = true;
        CodeInfoBarSeverity = InfoBarSeverity.Success;
        if (requestedCodes.Length == 1)
            SetCodeInfoBarTitle("Main_PngZipSaved".GetLocalized());
        else
            SetCodeInfoBarTitle("Main_PngsZipSaved".FormatLocalized(requestedCodes.Length));
    }

    [RelayCommand(CanExecute = nameof(CanRunBulkSaveOperation))]
    private async Task SaveSvgAsZip()
    {
        RequestedQrCodeItem[] requestedCodes = GetRequestedCodeSnapshot();
        if (requestedCodes.Length == 0)
            return;

        await SaveCurrentStateToHistory();

        bool saved = await SaveAllFilesAsZip(requestedCodes, FileKind.SVG);
        if (!saved)
            return;

        CodeInfoBarMessage = string.Empty;
        ShowCodeInfoBar = true;
        CodeInfoBarSeverity = InfoBarSeverity.Success;
        if (requestedCodes.Length == 1)
            SetCodeInfoBarTitle("Main_SvgZipSaved".GetLocalized());
        else
            SetCodeInfoBarTitle("Main_SvgsZipSaved".FormatLocalized(requestedCodes.Length));
    }

    [RelayCommand(CanExecute = nameof(CanRunBulkSaveOperation))]
    private async Task SaveBoth()
    {
        RequestedQrCodeItem[] requestedCodes = GetRequestedCodeSnapshot();
        if (requestedCodes.Length == 0)
            return;

        await SaveCurrentStateToHistory();

        string? savedFolder = await SaveAllFiles(requestedCodes, null, FileKind.PNG, FileKind.SVG);
        if (savedFolder is null)
            return;

        ShowSaveSuccessInfoBar(
            requestedCodes.Length == 1 ? "Main_BothSaved".GetLocalized() : "Main_BothMultipleSaved".FormatLocalized(requestedCodes.Length),
            savedFolder);
    }

    [RelayCommand(CanExecute = nameof(CanRunBulkSaveOperation))]
    private async Task SaveBothAsZip()
    {
        RequestedQrCodeItem[] requestedCodes = GetRequestedCodeSnapshot();
        if (requestedCodes.Length == 0)
            return;

        await SaveCurrentStateToHistory();

        bool saved = await SaveAllFilesAsZip(requestedCodes, FileKind.PNG, FileKind.SVG);
        if (!saved)
            return;

        CodeInfoBarMessage = string.Empty;
        ShowCodeInfoBar = true;
        CodeInfoBarSeverity = InfoBarSeverity.Success;
        if (requestedCodes.Length == 1)
            SetCodeInfoBarTitle("Main_BothZipSaved".GetLocalized());
        else
            SetCodeInfoBarTitle("Main_BothMultipleZipSaved".FormatLocalized(requestedCodes.Length));
    }

    [RelayCommand(CanExecute = nameof(CanRunBulkClipboardOperation))]
    private async Task CopyBothToClipboard()
    {
        if (IsBulkClipboardDisabled)
        {
            ShowClipboardDisabledInfoBar();
            return;
        }

        RequestedQrCodeItem[] requestedCodes = GetRequestedCodeSnapshot();
        if (requestedCodes.Length == 0)
            return;

        await SaveCurrentStateToHistory();

        try
        {
            StorageFolder folder = ApplicationData.Current.LocalCacheFolder;
            using QrRenderSettingsSnapshot renderSettings = CreateRenderSettingsSnapshot();
            IReadOnlyList<StorageFile> files = await qrExportService.CreateFilesAsync(folder, requestedCodes, renderSettings, FileKind.PNG, FileKind.SVG);

            if (files.Count == 0)
            {
                ShowClipboardCopyFailureInfoBar("Main_NothingToCopy".GetLocalized());
                return;
            }

            StorageFile? bitmapFile = files.Count == 2
                ? files.FirstOrDefault(file => string.Equals(file.FileType, ".png", StringComparison.OrdinalIgnoreCase))
                : null;
            ClipboardDataHelper.SetFiles(files, bitmapFile);

            ShowClipboardCopySuccessInfoBar(
                requestedCodes.Length == 1
                    ? "Main_BothCopied".GetLocalized()
                    : "Main_BothMultipleCopied".FormatLocalized(requestedCodes.Length));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to copy PNG and SVG QR Codes to the clipboard: {ex.Message}");
            ShowClipboardCopyFailureInfoBar("Main_BothClipboardFailed".GetLocalized());
        }
    }

    [RelayCommand]
    private void AddNewLine()
    {
        SetCurrentDocumentMetadata(QrContentKind.PlainText, null);

        string stringToAdd = "https://";
        if (!string.IsNullOrWhiteSpace(BaseText))
            stringToAdd = BaseText;

        if (string.IsNullOrWhiteSpace(UrlText))
            UrlText = stringToAdd;

        UrlText += $"\r{stringToAdd}";
    }

    [RelayCommand]
    private async Task SelectLogo()
    {
        LogoPickerModeIndex = 0;

        FileOpenPicker openPicker = new()
        {
            SuggestedStartLocation = PickerLocationId.PicturesLibrary,
        };
        foreach (string fileType in logoService.SupportedLogoFileTypes)
        {
            openPicker.FileTypeFilter.Add(fileType);
        }

        Window window = new();
        IntPtr windowHandle = WindowNative.GetWindowHandle(window);
        InitializeWithWindow.Initialize(openPicker, windowHandle);

        StorageFile file = await openPicker.PickSingleFileAsync();

        if (file is null)
            return;

        try
        {
            await LoadLogoFromStorageFileAsync(file);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to load logo image: {ex.Message}");
            ShowLogoLoadFailure("Main_LogoLoadFailedHelp".GetLocalized());
        }
    }

    [RelayCommand]
    private void RemoveLogo()
    {
        LogoImage?.Dispose();
        LogoImage = null;
        LogoSvgContent = null;
        CurrentLogoPath = null;
        IsEmojiLogoSelected = false;
    }

    [RelayCommand]
    private async Task RemoveLogoBackground()
    {
        if (LogoImage is null)
            return;

        RemoveBackgroundDialog dialog = new(LogoImage)
        {
            XamlRoot = App.MainWindow.Content.XamlRoot,
        };

        ContentDialogResult result = await dialog.ShowThemedAsync();

        if (result == ContentDialogResult.Primary && dialog.ResultBitmap is not null)
        {
            LogoImage?.Dispose();
            LogoImage = dialog.ResultBitmap;

            // Persist the background-removed logo to disk so CurrentLogoPath
            // is valid for SaveHistoryOnShutdown and CreateCurrentStateHistoryItem.
            await SaveLogoImageToDisk();
        }
    }

    private async Task LoadLogoFromStorageFileAsync(StorageFile file)
    {
        LogoImage?.Dispose();
        IsEmojiLogoSelected = false;
        LogoPickerModeIndex = 0;

        LogoImageResult loadedLogo = await logoService.LoadFromStorageFileAsync(file);
        LogoSvgContent = loadedLogo.SvgContent;
        LogoImage = loadedLogo.LogoImage;
        CurrentLogoPath = loadedLogo.LogoPath;
    }

    private async Task LoadRasterLogoFromStreamAsync(IRandomAccessStreamWithContentType stream, string? logoPath)
    {
        LogoImageResult rasterLogo = await logoService.LoadRasterFromStreamAsync(stream, logoPath);
        LogoSvgContent = rasterLogo.SvgContent;
        IsEmojiLogoSelected = false;
        LogoPickerModeIndex = 0;
        LogoImage = rasterLogo.LogoImage;
        CurrentLogoPath = rasterLogo.LogoPath;
    }

    private void ShowLogoLoadFailure(string message)
    {
        CodeInfoBarMessage = message;
        ShowCodeInfoBar = true;
        CodeInfoBarSeverity = InfoBarSeverity.Error;
        SetCodeInfoBarTitle("Main_LogoLoadFailed".GetLocalized());
    }

    /// <summary>
    /// Saves the current logo to the local LogoImages folder and updates <see cref="CurrentLogoPath"/>.
    /// SVG logos are saved as .svg; raster logos are saved as .png.
    /// </summary>
    private async Task<string?> SaveLogoImageToDisk()
    {
        try
        {
            string? savedLogoPath = await logoService.SaveLogoImageToDiskAsync(LogoImage, LogoSvgContent);
            if (savedLogoPath is not null)
                CurrentLogoPath = savedLogoPath;

            return savedLogoPath;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to save logo image: {ex.Message}");
            return null;
        }
    }

    private void BeginBulkSaveOperation(int totalItemCount)
    {
        BulkOperationTotalItemCount = totalItemCount;
        BulkOperationCompletedItemCount = 0;
        IsBulkOperationRunning = true;
        SavedFolderPath = string.Empty;
    }

    private void EndBulkSaveOperation()
    {
        IsBulkOperationRunning = false;
        BulkOperationCompletedItemCount = 0;
        BulkOperationTotalItemCount = 0;
    }

    private void UpdateBulkSaveProgress(int completedItemCount)
    {
        if (App.MainWindow.DispatcherQueue.HasThreadAccess)
        {
            BulkOperationCompletedItemCount = completedItemCount;
            return;
        }

        App.MainWindow.DispatcherQueue.TryEnqueue(() => BulkOperationCompletedItemCount = completedItemCount);
    }

    public async Task<string?> SaveAllFiles(RequestedQrCodeItem[] requestedCodes, string? overrideFolderPath = null, params FileKind[] fileKinds)
    {
        BeginBulkSaveOperation(requestedCodes.Length);

        try
        {
            using QrRenderSettingsSnapshot renderSettings = CreateRenderSettingsSnapshot();
            return await qrExportService.SaveFilesAsync(
                requestedCodes,
                renderSettings,
                QuickSaveLocation,
                overrideFolderPath,
                UpdateBulkSaveProgress,
                fileKinds);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to save QR Codes to files: {ex.Message}");
            ShowBulkOperationFailureInfoBar("Main_ExportFailed".GetLocalized(), "Main_ExportFilesFailedHelp".GetLocalized());
            return null;
        }
        finally
        {
            EndBulkSaveOperation();
        }
    }

    private void ShowSaveSuccessInfoBar(string title, string folderPath)
    {
        CodeInfoBarSeverity = InfoBarSeverity.Success;
        SetCodeInfoBarTitle(title);
        CodeInfoBarMessage = "Main_SavedToFolder".FormatLocalized(folderPath);
        SavedFolderPath = folderPath;
        ShowCodeInfoBar = true;
        copyInfoBarTimer.Start();
    }

    public async Task<bool> SaveAllFilesAsZip(RequestedQrCodeItem[] requestedCodes, params FileKind[] fileKinds)
    {
        BeginBulkSaveOperation(requestedCodes.Length);

        try
        {
            using QrRenderSettingsSnapshot renderSettings = CreateRenderSettingsSnapshot();
            return await qrExportService.SaveFilesAsZipAsync(requestedCodes, renderSettings, UpdateBulkSaveProgress, fileKinds);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to save QR Codes to zip: {ex.Message}");
            ShowBulkOperationFailureInfoBar("Main_ExportFailed".GetLocalized(), "Main_ExportZipFailedHelp".GetLocalized());
            return false;
        }
        finally
        {
            EndBulkSaveOperation();
        }
    }

    public async void OnNavigatedTo(object parameter)
    {
        backNavigationState = null;
        ShowBackButton = false;

        object? effectiveParameter = parameter;
        if (parameter is MainNavigationParameter mainNavigationParameter)
        {
            backNavigationState = mainNavigationParameter.BackNavigationState;
            ShowBackButton = backNavigationState is not null;
            effectiveParameter = mainNavigationParameter.Parameter;
        }

        loadingNavigationParameter = effectiveParameter;
        isNavigationLoading = true;
        try
        {
            await LoadNavigationParameterAsync(effectiveParameter);
        }
        finally
        {
            isNavigationLoading = false;
            loadingNavigationParameter = null;
        }

        await _historyLoadTask;
        _ = RefreshClipboardCapabilitiesAsync();
        _ = CheckSpreadsheetImportAvailability();
    }

    private async Task LoadNavigationParameterAsync(object? effectiveParameter)
    {
        // Load these in the background while the settings below fill in the page.
        _historyLoadTask = LoadHistoryItemsAsync();
        _brandLoadTask = LoadBrandItemsAsync();

        WarnWhenLikelyRedirector = await RedirectorWarningSettingsHelper.ReadWarningEnabledAsync(LocalSettingsService);
        SafeRedirectorDomains = await RedirectorWarningSettingsHelper.ReadSafeDomainsAsync(LocalSettingsService);
        MultiLineCodeMode = await LocalSettingsService.ReadSettingAsync<MultiLineCodeMode>(nameof(MultiLineCodeMode));
        UseSingleCodeForVCardByDefault = await LocalSettingsService.ReadSettingAsync<bool>(nameof(UseSingleCodeForVCardByDefault));
        BaseText = await LocalSettingsService.ReadSettingAsync<string>(nameof(BaseText)) ?? string.Empty;
        ApplyDocumentText(BaseText);
        WarnWhenNotUrl = await LocalSettingsService.ReadSettingAsync<bool>(nameof(WarnWhenNotUrl));
        HideMinimumSizeText = await LocalSettingsService.ReadSettingAsync<bool>(nameof(HideMinimumSizeText));
        UseAutoBrands = await LocalSettingsService.ReadSettingAsync<bool>(nameof(UseAutoBrands));
        RecommendUsingBrandThemes = await LocalSettingsService.ReadSettingAsync<bool?>(nameof(RecommendUsingBrandThemes)) ?? true;
        ShowSaveBothButton = await LocalSettingsService.ReadSettingAsync<bool>(nameof(ShowSaveBothButton));
        ShowPrintButton = await LocalSettingsService.ReadSettingAsync<bool?>(nameof(ShowPrintButton)) ?? false;
        ShowZipSaveOptions = await LocalSettingsService.ReadSettingAsync<bool?>(nameof(ShowZipSaveOptions)) ?? true;
        QuickSaveLocation = await LocalSettingsService.ReadSettingAsync<string>(nameof(QuickSaveLocation)) ?? string.Empty;
        MinSizeScanDistanceScaleFactor = await LocalSettingsService.ReadSettingAsync<double>(nameof(MinSizeScanDistanceScaleFactor));
        QrPaddingModules = BarcodeHelpers.NormalizeQrPaddingModules(
            await LocalSettingsService.ReadSettingAsync<double?>(nameof(QrPaddingModules)) ?? 2.0);
        AppLaunchCount = await LocalSettingsService.ReadSettingAsync<int?>(nameof(AppLaunchCount)) ?? 0;
        bool? showMainNavigationButtons = await LocalSettingsService.ReadSettingAsync<bool?>(nameof(ShowMainNavigationButtons));
        ShowMainNavigationButtons = showMainNavigationButtons ?? (AppLaunchCount > 0);
        if (showMainNavigationButtons is null)
        {
            await LocalSettingsService.SaveSettingAsync(nameof(ShowMainNavigationButtons), ShowMainNavigationButtons);
        }

        AppLaunchCount++;
        await LocalSettingsService.SaveSettingAsync(nameof(AppLaunchCount), AppLaunchCount);
        await LoadLastRunVersionAsync();
        HasUsedAddButton = await LocalSettingsService.ReadSettingAsync<bool>(nameof(HasUsedAddButton));
        ShowAddButtonTeachingTip = AppLaunchCount >= 3 && !HasUsedAddButton;
        HasUsedHistoryButton = await LocalSettingsService.ReadSettingAsync<bool>(nameof(HasUsedHistoryButton));
        ShowHistoryButtonTeachingTip = AppLaunchCount >= 6 && !HasUsedHistoryButton;
        HasUsedBrandButton = await LocalSettingsService.ReadSettingAsync<bool>(nameof(HasUsedBrandButton));
        BrandUrlMissingBehavior = await LocalSettingsService.ReadSettingAsync<BrandUrlMissingBehavior?>(nameof(BrandUrlMissingBehavior)) ?? BrandUrlMissingBehavior.Warn;
        BrandUrlMismatchBehavior = await LocalSettingsService.ReadSettingAsync<BrandUrlMismatchBehavior?>(nameof(BrandUrlMismatchBehavior)) ?? BrandUrlMismatchBehavior.Warn;
        HasSeenBrandUrlWarningTip = await LocalSettingsService.ReadSettingAsync<bool>(nameof(HasSeenBrandUrlWarningTip));
        if (MinSizeScanDistanceScaleFactor < 0.35)
        {
            MinSizeScanDistanceScaleFactor = 1;
            // reset to 1 if the value is too small, this can happen when settings are reset
            await LocalSettingsService.SaveSettingAsync(nameof(MinSizeScanDistanceScaleFactor), MinSizeScanDistanceScaleFactor);
        }

        bool useDefaultDesign = false;

        // Check if parameter is a HistoryItem with full state restoration
        if (effectiveParameter is HistoryItem historyItem)
        {
            RestoreFromHistoryItem(historyItem);
        }
        // Otherwise check for text rehydration from other pages
        else if (effectiveParameter is string textParam && !string.IsNullOrWhiteSpace(textParam))
        {
            ApplyDocumentText(textParam);
        }
        else if (effectiveParameter is not TitleBarSearchResult)
        {
            useDefaultDesign = true;

            // Load per-property defaults, then let default brand override them
            string? defaultFg = await LocalSettingsService.ReadSettingAsync<string>("DefaultForegroundColor");
            if (defaultFg is not null) ForegroundColor = HexToColor(defaultFg);

            string? defaultBg = await LocalSettingsService.ReadSettingAsync<string>("DefaultBackgroundColor");
            if (defaultBg is not null) BackgroundColor = HexToColor(defaultBg);

            string? defaultEc = await LocalSettingsService.ReadSettingAsync<string>("DefaultErrorCorrection");
            if (defaultEc is not null)
            {
                ErrorCorrectionOptions? match = ErrorCorrectionLevels
                    .FirstOrDefault(x => x.ErrorCorrectionLevel.ToString() == defaultEc);
                if (match.HasValue) SelectedOption = match.Value;
            }

            QrFramePreset? defaultFp = await LocalSettingsService.ReadSettingAsync<QrFramePreset?>("DefaultFramePreset");
            if (defaultFp.HasValue) FramePreset = defaultFp.Value;

            QrFrameTextSource? defaultFts = await LocalSettingsService.ReadSettingAsync<QrFrameTextSource?>("DefaultFrameTextSource");
            if (defaultFts.HasValue) FrameTextSource = defaultFts.Value;

            string? defaultFt = await LocalSettingsService.ReadSettingAsync<string>("DefaultFrameText");
            if (defaultFt is not null) FrameText = defaultFt;

            QrCodeAppearance? defaultAppearance = await LocalSettingsService.ReadSettingAsync<QrCodeAppearance>("DefaultAppearance");
            if (defaultAppearance is not null) Appearance = defaultAppearance;

            double? defaultDesignPadding = await LocalSettingsService.ReadSettingAsync<double?>("DefaultDesignPadding");
            if (defaultDesignPadding.HasValue) QrPaddingModules = defaultDesignPadding.Value;
        }

        // Everything from here on needs the brands or can wait until the page is showing.
        await _brandLoadTask;

        if (effectiveParameter is TitleBarSearchResult searchResult)
        {
            await ApplyTitleBarSearchNavigationAsync(searchResult);
        }
        else if (useDefaultDesign && BrandItems.FirstOrDefault(b => b.IsDefault) is BrandItem defaultBrand)
        {
            // Apply default brand last, after all settings are loaded
            _ = ApplyBrand(defaultBrand);
        }

        // Codes may already have been drawn without their automatic brands.
        if (UseAutoBrands && BrandItems.Count > 0 && !string.IsNullOrWhiteSpace(UrlText))
        {
            debounceTimer.Stop();
            debounceTimer.Start();
        }
    }

    private async Task ApplyTitleBarSearchNavigationAsync(TitleBarSearchResult searchResult)
    {
        switch (searchResult.Kind)
        {
            case TitleBarSearchResultKind.Brand when searchResult.BrandItem is not null:
                BrandItem brandToApply = BrandItems
                    .FirstOrDefault(item => item.Equals(searchResult.BrandItem))
                    ?? searchResult.BrandItem;
                await ApplyBrand(brandToApply);
                break;

            case TitleBarSearchResultKind.History when searchResult.HistoryItem is not null:
                RestoreFromHistoryItem(searchResult.HistoryItem);
                break;

            case TitleBarSearchResultKind.Faq:
                IsFaqPaneOpen = true;
                WeakReferenceMessenger.Default.Send(new RequestPaneChange(
                    MainViewPanes.Faq,
                    PaneState.Open,
                    searchResult.SearchText));
                break;
        }
    }

    private void RestoreFromHistoryItem(HistoryItem historyItem)
    {
        ApplyDesignState(QrCodeDesignStateMapper.FromHistoryItem(historyItem));
    }

    public void OnNavigatedFrom()
    {
        try
        {
            placeholderTextTimer.Stop();
            placeholderTextTimer.Tick -= PlaceholderTextTimer_Tick;

            debounceTimer.Stop();
            debounceTimer.Tick -= DebounceTimer_Tick;

            copyInfoBarTimer.Stop();
            copyInfoBarTimer.Tick -= CopyInfoBarTimer_Tick;

            Clipboard.ContentChanged -= Clipboard_ContentChanged;

            WeakReferenceMessenger.Default.UnregisterAll(this);

            // Saving before history has loaded would replace the stored history with this one item.
            if (_isHistoryLoaded && !string.IsNullOrWhiteSpace(UrlText))
                SaveHistoryOnShutdown();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ OnNavigatedFrom error: {ex}");
        }
        finally
        {
            foreach (BarcodeImageItem item in QrCodeBitmaps)
                DisposeCommonBrandLogo(item);

            LogoImage?.Dispose();
        }
    }

    private void SaveHistoryOnShutdown()
    {
        try
        {
            HistoryItem historyItem = QrCodeDesignStateMapper.ToHistoryItem(CreateCurrentDesignState(CurrentLogoPath));
            historyService.SaveSnapshotOnShutdown(HistoryItems, historyItem);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ SaveHistoryOnShutdown error: {ex}");
        }
    }

    [RelayCommand]
    public async Task SaveCurrentStateToHistory()
    {
        await _historyLoadTask;
        if (!_isHistoryLoaded)
            return;

        // Save logo image to local app storage if present
        string? logoImagePath = await SaveLogoImageToDisk();

        HistoryItem historyItem = QrCodeDesignStateMapper.ToHistoryItem(CreateCurrentDesignState(logoImagePath ?? CurrentLogoPath));
        await historyService.AddOrReplaceAndSaveAsync(HistoryItems, historyItem);
    }

    [RelayCommand]
    private async Task RemoveHistoryItem(HistoryItem historyItem)
    {
        if (historyItem is null)
            return;

        HistoryItems.Remove(historyItem);
        await historyService.SaveAsync(HistoryItems);
    }

    private QrCodeDesignState CreateCurrentDesignState(string? logoImagePath = null)
    {
        return new QrCodeDesignState
        {
            CodesContent = UrlText,
            ContentKind = currentContentKind,
            MultiLineCodeModeOverride = multiLineCodeModeOverride,
            CommonBrandCodes = [.. commonBrandCodes],
            Foreground = ForegroundColor,
            Background = BackgroundColor,
            ErrorCorrection = SelectedOption.ErrorCorrectionLevel,
            LogoImagePath = logoImagePath,
            LogoEmoji = HasEmojiLogoSelection ? SelectedEmojiOption?.Emoji : null,
            LogoEmojiStyle = HasEmojiLogoSelection ? GetSelectedEmojiStyle() : null,
            LogoSizePercentage = LogoSizePercentage,
            LogoPaddingPixels = LogoPaddingPixels,
            FramePreset = FramePreset,
            FrameTextSource = FrameTextSource,
            FrameText = FrameText,
            Appearance = Appearance,
            QrPaddingModules = QrPaddingModules,
        };
    }

    private void ApplyDesignState(QrCodeDesignState state)
    {
        designBeforePreset = null;
        UndoDesignPresetCommand.NotifyCanExecuteChanged();
        SetCurrentDocumentMetadata(state.ContentKind, state.MultiLineCodeModeOverride);
        UrlText = state.CodesContent;
        commonBrandCodes.Clear();
        commonBrandCodes.UnionWith(state.CommonBrandCodes.Where(code => CommonBrandCatalog.FindMatching(code) is not null));
        commonBrandCodes.IntersectWith(EnumerateRequestedCodeTexts());
        ForegroundColor = state.Foreground;
        BackgroundColor = state.Background;
        SelectedOption = ErrorCorrectionLevels.First(x => x.ErrorCorrectionLevel == state.ErrorCorrection);
        _ = RestoreLogoAsync(state.LogoImagePath, state.LogoEmoji, state.LogoEmojiStyle, clearWhenMissing: true);
        LogoSizePercentage = state.LogoSizePercentage;
        LogoPaddingPixels = state.LogoPaddingPixels;
        FramePreset = state.FramePreset;
        FrameTextSource = state.FrameTextSource;
        FrameText = state.FrameText ?? string.Empty;
        Appearance = state.Appearance;
        if (state.QrPaddingModules.HasValue)
            QrPaddingModules = state.QrPaddingModules.Value;
        debounceTimer.Stop();
        debounceTimer.Start();
    }
}