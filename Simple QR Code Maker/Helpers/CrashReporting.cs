using Simple_QR_Code_Maker.Core.Services;
using Simple_QR_Code_Maker.Models;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Windows.Storage;

namespace Simple_QR_Code_Maker.Helpers;

/// <summary>
/// Records errors and the last actions of this session on the device, so that the user can choose
/// to send them after the next launch. Nothing is sent automatically.
/// </summary>
internal static class CrashReporting
{
    private static CrashLog? log;

    [ThreadStatic]
    private static Exception? lastThrown;

    public static void Start()
    {
        // Stopping the debugger ends the app without closing it, which would look like a crash.
        if (Debugger.IsAttached)
            return;

        log = new CrashLog(Path.Combine(GetAppDataFolder(), "CrashReports"), GetDetails(), TimeProvider.System);
        AppDomain.CurrentDomain.FirstChanceException += (_, e) => lastThrown = e.Exception;
        // Raised by Environment.Exit, which closing the main window calls, but not by a crash.
        AppDomain.CurrentDomain.ProcessExit += (_, _) => EndCleanly();
    }

    /// <inheritdoc cref="CrashLog.AddAction"/>
    public static void AddAction(string action) => log?.AddAction(action);

    /// <inheritdoc cref="CrashLog.AddError"/>
    public static void AddError(string source, Exception exception, bool isReportable = true)
        => log?.AddError(source, exception, isReportable);

    public static void AddUIError(Microsoft.UI.Xaml.UnhandledExceptionEventArgs args)
    {
        // Read this first, because getting args.Exception can throw and catch exceptions itself.
        Exception? thrown = lastThrown;
        Exception reported = args.Exception;
        AddError("UI thread", reported);

        // WinUI can report a new exception without the original stack trace. Add the original if it matches.
        if (thrown is not null && !ReferenceEquals(thrown, reported) && thrown.HResult == reported.HResult)
            AddError("UI thread, as first thrown", thrown);
    }

    public static void EndCleanly() => log?.EndCleanly();

    public static CrashReport? GetReportToOffer() => log?.GetReportToOffer();

    // This runs before the host is built, so unpackaged runs cannot use the folder from appsettings.json.
    private static string GetAppDataFolder() => RuntimeHelper.IsMSIX
        ? ApplicationData.Current.LocalFolder.Path
        : SettingsStoragePaths.GetFolder(new RuntimeEnvironment().LocalApplicationDataPath, new LocalSettingsOptions());

    // Diagnostics stay in English. CrashLog compares the first line to detect app updates.
    private static string GetDetails() => string.Join(Environment.NewLine,
        $"Simple QR Code Maker {AppVersionHelper.GetCurrentVersionString()} ({RuntimeInformation.ProcessArchitecture})",
        $"Windows: {Environment.OSVersion.Version} ({RuntimeInformation.OSArchitecture})",
        $"Runtime: {RuntimeInformation.FrameworkDescription}",
        $"Windows language: {CultureInfo.InstalledUICulture.Name}, display: {CultureInfo.CurrentUICulture.Name}");
}
