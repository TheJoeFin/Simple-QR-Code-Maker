using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Microsoft.Windows.Globalization;
using Simple_QR_Code_Maker.Activation;
using Simple_QR_Code_Maker.Contracts.Services;
using Simple_QR_Code_Maker.Core.Contracts.Services;
using Simple_QR_Code_Maker.Core.Services;
using Simple_QR_Code_Maker.Helpers;
using Simple_QR_Code_Maker.Models;
using Simple_QR_Code_Maker.Services;
using Simple_QR_Code_Maker.ViewModels;
using Simple_QR_Code_Maker.Views;
using System.Diagnostics;
using System.Globalization;
using Windows.Storage;

namespace Simple_QR_Code_Maker;

// To learn more about WinUI 3, see https://docs.microsoft.com/windows/apps/winui/winui3/.
public partial class App : Application
{
    // The .NET Generic Host provides dependency injection, configuration, logging, and other services.
    // https://docs.microsoft.com/dotnet/core/extensions/generic-host
    // https://docs.microsoft.com/dotnet/core/extensions/dependency-injection
    // https://docs.microsoft.com/dotnet/core/extensions/configuration
    // https://docs.microsoft.com/dotnet/core/extensions/logging
    public IHost Host
    {
        get;
    }

    public static T GetService<T>()
        where T : class
    {
        if ((App.Current as App)!.Host.Services.GetService(typeof(T)) is not T service)
        {
            throw new ArgumentException($"{typeof(T)} needs to be registered in ConfigureServices within App.xaml.cs.");
        }

        return service;
    }

    private static readonly Lazy<WindowEx> mainWindow = new(() => new MainWindow());

    public static WindowEx MainWindow => mainWindow.Value;

    public App()
    {
        // Register these first so that errors during startup are recorded too.
        CrashReporting.Start();
        UnhandledException += App_UnhandledException;
        TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

        ConfigurePseudoLocale();
        ApplyUiCultureFromLanguageOverride();
        InitializeComponent();

        Host = Microsoft.Extensions.Hosting.Host.
        CreateDefaultBuilder().
        UseContentRoot(AppContext.BaseDirectory).
        ConfigureServices((context, services) =>
        {
            // Default Activation Handler
            services.AddTransient<ActivationHandler<LaunchActivatedEventArgs>, DefaultActivationHandler>();

            // Other Activation Handlers
            services.AddTransient<IActivationHandler, ShareTargetActivationHandler>();

            // Services
            services.AddTransient<IWebViewService, WebViewService>();
            services.AddSingleton<IRuntimeEnvironment, RuntimeEnvironment>();
            services.AddSingleton<PackagedSettingsStore>();
            services.AddSingleton<FileSettingsStore>(provider =>
            {
                LocalSettingsOptions options = provider.GetRequiredService<IOptions<LocalSettingsOptions>>().Value;
                string folder = SettingsStoragePaths.GetFolder(provider.GetRequiredService<IRuntimeEnvironment>().LocalApplicationDataPath, options);
                return new FileSettingsStore(new AtomicJsonFileStore(folder), options.LocalSettingsFile ?? SettingsStoragePaths.DefaultFileName);
            });
            services.AddSingleton<ILocalSettingsService>(provider => new LocalSettingsService(
                provider.GetRequiredService<IRuntimeEnvironment>(),
                provider.GetRequiredService<PackagedSettingsStore>(),
                provider.GetRequiredService<FileSettingsStore>()));
            services.AddSingleton<IJsonFileStore>(provider => new AtomicJsonFileStore(GetAppDataFolder(provider)));
            services.AddSingleton<IBrandStore, BrandStore>();
            services.AddSingleton<IHistoryStore>(provider =>
            {
                IRuntimeEnvironment runtime = provider.GetRequiredService<IRuntimeEnvironment>();
                ISettingsStore legacySettings;
                if (runtime.IsPackaged)
                {
                    legacySettings = provider.GetRequiredService<PackagedSettingsStore>();
                }
                else
                {
                    LocalSettingsOptions options = provider.GetRequiredService<IOptions<LocalSettingsOptions>>().Value;
                    string legacyFolder = SettingsStoragePaths.GetLegacyHistoryFolder(runtime.LocalApplicationDataPath);
                    string settingsFolder = SettingsStoragePaths.GetFolder(runtime.LocalApplicationDataPath, options);
                    bool isSameSettingsFile = string.Equals(Path.GetFullPath(settingsFolder), Path.GetFullPath(legacyFolder), StringComparison.OrdinalIgnoreCase)
                        && string.Equals(options.LocalSettingsFile ?? SettingsStoragePaths.DefaultFileName, SettingsStoragePaths.DefaultFileName, StringComparison.OrdinalIgnoreCase);
                    legacySettings = isSameSettingsFile
                        ? provider.GetRequiredService<FileSettingsStore>()
                        : new FileSettingsStore(new AtomicJsonFileStore(legacyFolder));
                }
                return new HistoryStore(provider.GetRequiredService<IJsonFileStore>(), legacySettings, TimeProvider.System);
            });
            services.AddSingleton<IHistoryImageStore>(provider => new HistoryImageStore(
                Path.Combine(GetAppDataFolder(provider), "DecodingHistoryImages"), TimeProvider.System));
            services.AddSingleton<IDecodingHistoryStore, DecodingHistoryStore>();
            services.AddSingleton<IThemeSelectorService, ThemeSelectorService>();
            services.AddSingleton<IActivationService, ActivationService>();
            services.AddSingleton<IPageService, PageService>();
            services.AddSingleton<INavigationService, NavigationService>();
            services.AddSingleton<IBrandService, BrandService>();
            services.AddSingleton<IHistoryService, HistoryService>();
            services.AddSingleton<ILogoService, LogoService>();
            services.AddSingleton<IQrExportService, QrExportService>();
            services.AddSingleton<IPrintService, PrintService>();

            // Core Services
            services.AddSingleton<IFileService, FileService>();

            // Views and ViewModels
            services.AddTransient<AboutQrCodesWebViewModel>();
            services.AddTransient<AboutQrCodesWebPage>();
            services.AddTransient<DecodingViewModel>();
            services.AddTransient<DecodingPage>();
            services.AddTransient<SettingsViewModel>();
            services.AddTransient<SettingsPage>();
            services.AddTransient<MainViewModel>();
            services.AddTransient<MainPage>();
            services.AddTransient<EmailBuilderDialogViewModel>();
            services.AddTransient<GenerateIdsDialogViewModel>();
            services.AddTransient<LicensesDialogViewModel>();
            services.AddTransient<RemoveBackgroundDialogViewModel>();
            services.AddTransient<UrlBuilderDialogViewModel>();
            services.AddTransient<BrandEditDialogViewModel>();
            services.AddTransient<VCardBuilderDialogViewModel>();
            services.AddTransient<WifiBuilderDialogViewModel>();
            services.AddTransient<SpreadsheetImportViewModel>();
            services.AddTransient<SpreadsheetImportPage>();
            services.AddTransient<FolderSummaryViewModel>();
            services.AddTransient<FolderSummaryPage>();
            services.AddTransient<ShellViewModel>();
            services.AddTransient<ShellPage>();

            // Configuration
            services.Configure<LocalSettingsOptions>(context.Configuration.GetSection(nameof(LocalSettingsOptions)));
        }).
        Build();
    }

    // ApplicationData.Current throws without package identity, so unpackaged runs use the settings folder.
    private static string GetAppDataFolder(IServiceProvider provider)
    {
        IRuntimeEnvironment runtime = provider.GetRequiredService<IRuntimeEnvironment>();
        if (runtime.IsPackaged)
            return ApplicationData.Current.LocalFolder.Path;

        LocalSettingsOptions options = provider.GetRequiredService<IOptions<LocalSettingsOptions>>().Value;
        return SettingsStoragePaths.GetFolder(runtime.LocalApplicationDataPath, options);
    }

    // The language picker only sets PrimaryLanguageOverride, so Humanizer and other .NET formatting
    // would otherwise keep following the Windows language. Mirror the override into the .NET UI culture.
    private static void ApplyUiCultureFromLanguageOverride()
    {
        if (!RuntimeHelper.IsMSIX)
            return;

        try
        {
            // The Windows App SDK getter does not see the persisted package setting at startup.
            string language = Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride;
            if (string.IsNullOrEmpty(language)
                || language.StartsWith("qps", StringComparison.OrdinalIgnoreCase))
                return;

            CultureInfo culture = CultureInfo.GetCultureInfo(language);
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            CultureInfo.CurrentUICulture = culture;
        }
        catch (CultureNotFoundException ex)
        {
            Debug.WriteLine($"UI culture override ignored: {ex.Message}");
        }
    }

    private static void ConfigurePseudoLocale()
    {
#if PSEUDO_LOCALE_ACCENTED
        ApplicationLanguages.PrimaryLanguageOverride = "qps-ploc";
#elif PSEUDO_LOCALE_MIRRORED
        ApplicationLanguages.PrimaryLanguageOverride = "qps-plocm";
#else
        if (!RuntimeHelper.IsMSIX)
            return;

        // Clear only an earlier localization test override from the persisted Windows setting.
        // The Windows.Globalization setter accepts an empty string and removes the override.
        string language = Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride;
        if (string.Equals(language, "qps-ploc", StringComparison.OrdinalIgnoreCase)
            || string.Equals(language, "qps-plocm", StringComparison.OrdinalIgnoreCase))
            Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = string.Empty;
#endif
    }

    private void App_UnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        CrashReporting.AddUIError(e);
        Debug.WriteLine($"❌ UnhandledException: {e.Exception}");
        Debug.WriteLine($"   Message: {e.Message}");
        Debug.WriteLine($"   StackTrace: {e.Exception.StackTrace}");
        if (e.Exception.InnerException is not null)
        {
            Debug.WriteLine($"   InnerException: {e.Exception.InnerException}");
        }

        e.Handled = true;
    }

    private void TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        // The user did not notice these, so they do not lead to a report on their own.
        CrashReporting.AddError("Background task", e.Exception, isReportable: false);
        Debug.WriteLine($"❌ UnobservedTaskException: {e.Exception}");
        e.SetObserved();
    }

    private void CurrentDomain_UnhandledException(object sender, System.UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
            CrashReporting.AddError("Unhandled, ended the app", exception);
        Debug.WriteLine($"❌ AppDomain.UnhandledException: {e.ExceptionObject}");
        Debug.WriteLine($"   IsTerminating: {e.IsTerminating}");
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        base.OnLaunched(args);

        // Check if the app was activated via share target or other non-launch activation.
        AppInstance appInstance = Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent();
        AppActivationArguments activatedArgs = appInstance.GetActivatedEventArgs();
        CrashReporting.AddAction($"Launched: {activatedArgs?.Kind}");

        if (activatedArgs?.Kind == Microsoft.Windows.AppLifecycle.ExtendedActivationKind.ShareTarget
            && activatedArgs.Data is Windows.ApplicationModel.Activation.ShareTargetActivatedEventArgs shareArgs)
        {
            await App.GetService<IActivationService>().ActivateAsync(shareArgs);
        }
        else
        {
            await App.GetService<IActivationService>().ActivateAsync(args);
            if (MainWindow.Content is ShellPage shellPage)
                await shellPage.OfferCrashReportAsync();
        }
    }
}