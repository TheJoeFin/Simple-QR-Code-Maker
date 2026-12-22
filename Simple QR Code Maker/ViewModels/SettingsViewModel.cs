using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Simple_QR_Code_Maker.Contracts.Services;
using Simple_QR_Code_Maker.Contracts.ViewModels;
using Simple_QR_Code_Maker.Helpers;
using Simple_QR_Code_Maker.Models;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Windows.Input;
using Windows.Globalization;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using WinRT.Interop;

namespace Simple_QR_Code_Maker.ViewModels;

public partial class SettingsViewModel : ObservableRecipient, INavigationAware, ITitleBarBackNavigation
{
    private readonly IThemeSelectorService _themeSelectorService;

    [ObservableProperty]
    public partial ElementTheme ElementTheme { get; set; }

    [ObservableProperty]
    public partial string VersionDescription { get; set; }

    [ObservableProperty]
    public partial LaunchMode LaunchMode { get; set; } = LaunchMode.CreatingQrCodes;

    [ObservableProperty]
    public partial MultiLineCodeMode MultiLineCodeMode { get; set; } = MultiLineCodeMode.OneLineOneCode;

    [ObservableProperty]
    public partial string BaseText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool WarnWhenNotUrl { get; set; } = true;

    [ObservableProperty]
    public partial bool WarnWhenLikelyRedirector { get; set; } = RedirectorWarningSettingsHelper.DefaultWarnWhenLikelyRedirector;

    [ObservableProperty]
    public partial bool HideMinimumSizeText { get; set; } = false;

    [ObservableProperty]
    public partial bool ShowSaveBothButton { get; set; } = false;

    [ObservableProperty]
    public partial bool ShowPrintButton { get; set; } = false;

    [ObservableProperty]
    public partial bool ShowZipSaveOptions { get; set; } = true;

    [ObservableProperty]
    public partial bool UseAutoBrands { get; set; } = false;

    [ObservableProperty]
    public partial bool RecommendUsingBrandThemes { get; set; } = true;

    [ObservableProperty]
    public partial BrandUrlMissingBehavior BrandUrlMissingBehavior { get; set; } = BrandUrlMissingBehavior.Warn;

    [ObservableProperty]
    public partial BrandUrlMismatchBehavior BrandUrlMismatchBehavior { get; set; } = BrandUrlMismatchBehavior.Warn;

    [ObservableProperty]
    public partial double MinSizeScanDistanceScaleFactor { get; set; } = 1.0;

    [ObservableProperty]
    public partial string MaxScanDistanceText { get; set; } = "Settings_DefaultMaxScanDistance".GetLocalized();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(QrPaddingDescription))]
    [NotifyPropertyChangedFor(nameof(QrPaddingSettingsDescription))]
    public partial double QrPaddingModules { get; set; } = 2.0;

    [ObservableProperty]
    public partial string QuickSaveLocation { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasQuickSaveLocation { get; set; } = false;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDefaultForegroundColor))]
    [NotifyPropertyChangedFor(nameof(DefaultForegroundColorText))]
    [NotifyPropertyChangedFor(nameof(DefaultForegroundColorBrush))]
    public partial Windows.UI.Color? DefaultForegroundColor { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDefaultBackgroundColor))]
    [NotifyPropertyChangedFor(nameof(DefaultBackgroundColorText))]
    [NotifyPropertyChangedFor(nameof(DefaultBackgroundColorBrush))]
    public partial Windows.UI.Color? DefaultBackgroundColor { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDefaultErrorCorrection))]
    [NotifyPropertyChangedFor(nameof(DefaultErrorCorrectionText))]
    public partial string? DefaultErrorCorrection { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDefaultFramePreset))]
    [NotifyPropertyChangedFor(nameof(DefaultFramePresetText))]
    public partial QrFramePreset? DefaultFramePresetValue { get; set; }

    public bool HasDefaultForegroundColor => DefaultForegroundColor.HasValue;
    public bool HasDefaultBackgroundColor => DefaultBackgroundColor.HasValue;
    public bool HasDefaultErrorCorrection => !string.IsNullOrEmpty(DefaultErrorCorrection);
    public bool HasDefaultFramePreset => DefaultFramePresetValue.HasValue;

    public string DefaultForegroundColorText => DefaultForegroundColor.HasValue
        ? ColorToHex(DefaultForegroundColor.Value)
        : "Settings_DefaultForeground".GetLocalized();

    public string DefaultBackgroundColorText => DefaultBackgroundColor.HasValue
        ? ColorToHex(DefaultBackgroundColor.Value)
        : "Settings_DefaultBackground".GetLocalized();

    public string DefaultErrorCorrectionText => DefaultErrorCorrection switch
    {
        "L" => "Settings_CorrectionLow".GetLocalized(),
        "M" => "Settings_CorrectionMedium".GetLocalized(),
        "Q" => "Settings_CorrectionQuarter".GetLocalized(),
        "H" => "Settings_CorrectionHigh".GetLocalized(),
        _ => "Settings_DefaultCorrection".GetLocalized()
    };

    public string DefaultFramePresetText => DefaultFramePresetValue.HasValue
        ? LocalizedDisplay.FrameDescription(DefaultFramePresetValue)
        : "Settings_DefaultFrame".GetLocalized();

    public Brush DefaultForegroundColorBrush => DefaultForegroundColor.HasValue
        ? new SolidColorBrush(DefaultForegroundColor.Value)
        : new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0, 0, 0));

    public Brush DefaultBackgroundColorBrush => DefaultBackgroundColor.HasValue
        ? new SolidColorBrush(DefaultBackgroundColor.Value)
        : new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255));

    [ObservableProperty]
    public partial bool ExportIncludeSettings { get; set; } = true;

    [ObservableProperty]
    public partial bool ExportIncludeBrands { get; set; } = true;

    [ObservableProperty]
    public partial bool ExportIncludeHistory { get; set; } = true;

    [ObservableProperty]
    public partial string ImportExportStatusMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial InfoBarSeverity ImportExportStatusSeverity { get; set; } = InfoBarSeverity.Success;

    public ObservableCollection<string> SafeRedirectorDomains { get; } = [];

    public bool HasImportExportStatus => !string.IsNullOrEmpty(ImportExportStatusMessage);

    public bool HasSafeRedirectorDomains => SafeRedirectorDomains.Count > 0;

    public string SafeRedirectorDomainsEmptyStateText => HasSafeRedirectorDomains
        ? string.Empty
        : "Settings_NoSafeDomains".GetLocalized();

    partial void OnImportExportStatusMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasImportExportStatus));
    }

    private readonly DispatcherTimer importExportStatusTimer = new();

    private readonly DispatcherTimer settingChangedDebounceTimer = new();

    private bool _isLoading;

    private HistoryItem? navigationHistoryItem = null;
    private NavigationRestoreState? backNavigationState = null;

    private INavigationService NavigationService { get; }
    public ILocalSettingsService LocalSettingsService { get; }

    public ICommand SwitchThemeCommand { get; }

    public IReadOnlyList<LanguageOption> AvailableLanguages { get; }

    public bool CanUseTitleBarBack => true;

    [RelayCommand]
    private async Task SwitchLaunchMode(object param)
    {
        if (param is not string stringMode)
            return;

        bool parsed = Enum.TryParse(stringMode, out LaunchMode mode);

        if (!parsed)
            return;

        LaunchMode = mode;
        await LocalSettingsService.SaveSettingAsync(nameof(LaunchMode), LaunchMode);
    }

    [RelayCommand]
    private async Task SwitchMultiLineMode(object param)
    {
        if (param is not string stringMode)
            return;

        bool parsed = Enum.TryParse(stringMode, out MultiLineCodeMode mode);

        if (!parsed)
            return;

        MultiLineCodeMode = mode;
        await LocalSettingsService.SaveSettingAsync(nameof(MultiLineCodeMode), MultiLineCodeMode);
    }

    [RelayCommand]
    private async Task SwitchBrandUrlMissingBehavior(object param)
    {
        if (param is not string stringMode)
            return;

        if (!Enum.TryParse(stringMode, out BrandUrlMissingBehavior mode))
            return;

        BrandUrlMissingBehavior = mode;
        await LocalSettingsService.SaveSettingAsync(nameof(BrandUrlMissingBehavior), BrandUrlMissingBehavior);
    }

    [RelayCommand]
    private async Task SwitchBrandUrlMismatchBehavior(object param)
    {
        if (param is not string stringMode)
            return;

        if (!Enum.TryParse(stringMode, out BrandUrlMismatchBehavior mode))
            return;

        BrandUrlMismatchBehavior = mode;
        await LocalSettingsService.SaveSettingAsync(nameof(BrandUrlMismatchBehavior), BrandUrlMismatchBehavior);
    }

    [RelayCommand]
    private async Task ResetErrorCorrectionDefaultAsync()
    {
        DefaultErrorCorrection = null;
        await LocalSettingsService.SaveSettingAsync("DefaultErrorCorrection", (string?)null);
    }

    [RelayCommand]
    private async Task ResetFramePresetDefaultAsync()
    {
        DefaultFramePresetValue = null;
        await LocalSettingsService.SaveSettingAsync("DefaultFramePreset", (QrFramePreset?)null);
        await LocalSettingsService.SaveSettingAsync("DefaultFrameTextSource", (QrFrameTextSource?)null);
        await LocalSettingsService.SaveSettingAsync("DefaultFrameText", (string?)null);
        await LocalSettingsService.SaveSettingAsync("DefaultAppearance", (QrCodeAppearance?)null);
        await LocalSettingsService.SaveSettingAsync("DefaultDesignPadding", (double?)null);
    }

    [RelayCommand]
    private async Task ResetForegroundDefaultAsync()
    {
        DefaultForegroundColor = null;
        await LocalSettingsService.SaveSettingAsync("DefaultForegroundColor", (string?)null);
    }

    [RelayCommand]
    private async Task ResetBackgroundDefaultAsync()
    {
        DefaultBackgroundColor = null;
        await LocalSettingsService.SaveSettingAsync("DefaultBackgroundColor", (string?)null);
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

    public SettingsViewModel(IThemeSelectorService themeSelectorService, INavigationService navigationService, ILocalSettingsService localSettingsService)
    {
        NavigationService = navigationService;
        LocalSettingsService = localSettingsService;
        _themeSelectorService = themeSelectorService;
        ElementTheme = _themeSelectorService.Theme;
        VersionDescription = GetVersionDescription();
        AvailableLanguages = CreateAvailableLanguages();

        settingChangedDebounceTimer.Interval = TimeSpan.FromMilliseconds(500);
        settingChangedDebounceTimer.Tick -= SettingChangedDebounceTimer_Tick;
        settingChangedDebounceTimer.Tick += SettingChangedDebounceTimer_Tick;

        importExportStatusTimer.Interval = TimeSpan.FromSeconds(6);
        importExportStatusTimer.Tick += (s, e) =>
        {
            importExportStatusTimer.Stop();
            ImportExportStatusMessage = string.Empty;
        };

        SafeRedirectorDomains.CollectionChanged += (s, e) =>
        {
            OnPropertyChanged(nameof(HasSafeRedirectorDomains));
            OnPropertyChanged(nameof(SafeRedirectorDomainsEmptyStateText));
        };

        SwitchThemeCommand = new RelayCommand<ElementTheme>(
            async (param) =>
            {
                if (ElementTheme != param)
                {
                    ElementTheme = param;
                    await _themeSelectorService.SetThemeAsync(param);
                }
            });
    }

    private static IReadOnlyList<LanguageOption> CreateAvailableLanguages()
    {
        List<LanguageOption> languages =
        [
            new(string.Empty, "Settings_Language_SystemDefault".GetLocalized()),
        ];

        // ApplicationLanguages needs package identity; an unpackaged app has no manifest languages to offer.
        if (!RuntimeHelper.IsMSIX)
            return languages;

        string languageOverride = ApplicationLanguages.PrimaryLanguageOverride;

        foreach (string languageTag in (ApplicationLanguages.ManifestLanguages ?? [])
            .Where(tag => !tag.StartsWith("qps-", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tag, languageOverride, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(tag => GetLanguageDisplayName(tag), StringComparer.CurrentCultureIgnoreCase))
        {
            languages.Add(new(languageTag, GetLanguageDisplayName(languageTag)));
        }

        return languages;
    }

    private static string GetLanguageDisplayName(string languageTag)
    {
        try
        {
            CultureInfo culture = CultureInfo.GetCultureInfo(languageTag);
            return culture.NativeName;
        }
        catch (CultureNotFoundException)
        {
            return languageTag;
        }
    }

    public bool IsLanguageSelectionAvailable => RuntimeHelper.IsMSIX;

    public int GetSelectedLanguageIndex()
    {
        if (!RuntimeHelper.IsMSIX)
            return 0;

        // The Windows App SDK getter only reads the current process, not the saved package setting.
        string languageTag = ApplicationLanguages.PrimaryLanguageOverride;
        for (int index = 0; index < AvailableLanguages.Count; index++)
        {
            if (string.Equals(AvailableLanguages[index].LanguageTag, languageTag, StringComparison.OrdinalIgnoreCase))
                return index;
        }

        return 0;
    }

    public void SelectLanguage(int index)
    {
        if (!RuntimeHelper.IsMSIX)
            return;

        // "Use Windows language" has an empty tag, which removes the override.
        ApplicationLanguages.PrimaryLanguageOverride = AvailableLanguages[index].LanguageTag;
    }

    private async void SettingChangedDebounceTimer_Tick(object? sender, object e)
    {
        settingChangedDebounceTimer.Stop();
        await SaveAllSettingsAsync();
    }

    private async Task SaveAllSettingsAsync()
    {
        Trace.WriteLine("[SettingsVM] SaveAllSettingsAsync started");
        await SaveSingleSettingAsync(nameof(LaunchMode), LaunchMode);
        await SaveSingleSettingAsync(nameof(MultiLineCodeMode), MultiLineCodeMode);
        await SaveSingleSettingAsync(nameof(BaseText), BaseText);
        await SaveSingleSettingAsync(nameof(WarnWhenNotUrl), WarnWhenNotUrl);
        await RedirectorWarningSettingsHelper.SaveWarningEnabledAsync(LocalSettingsService, WarnWhenLikelyRedirector);
        await SaveSingleSettingAsync(nameof(HideMinimumSizeText), HideMinimumSizeText);
        await SaveSingleSettingAsync(nameof(ShowSaveBothButton), ShowSaveBothButton);
        await SaveSingleSettingAsync(nameof(ShowPrintButton), ShowPrintButton);
        await SaveSingleSettingAsync(nameof(ShowZipSaveOptions), ShowZipSaveOptions);
        await SaveSingleSettingAsync(nameof(UseAutoBrands), UseAutoBrands);
        await SaveSingleSettingAsync(nameof(RecommendUsingBrandThemes), RecommendUsingBrandThemes);
        await SaveSingleSettingAsync(nameof(BrandUrlMissingBehavior), BrandUrlMissingBehavior);
        await SaveSingleSettingAsync(nameof(BrandUrlMismatchBehavior), BrandUrlMismatchBehavior);
        await SaveSingleSettingAsync(nameof(MinSizeScanDistanceScaleFactor), MinSizeScanDistanceScaleFactor);
        await SaveSingleSettingAsync(nameof(QrPaddingModules), QrPaddingModules);
        await SaveSingleSettingAsync(nameof(QuickSaveLocation), QuickSaveLocation);
        await RedirectorWarningSettingsHelper.SaveSafeDomainsAsync(LocalSettingsService, SafeRedirectorDomains);
        Trace.WriteLine("[SettingsVM] SaveAllSettingsAsync completed");
    }

    private async Task SaveSingleSettingAsync<T>(string key, T value)
    {
        try
        {
            Trace.WriteLine($"[SettingsVM] Saving '{key}'");
            await LocalSettingsService.SaveSettingAsync(key, value);
        }
        catch (Exception ex)
        {
            Trace.TraceError($"[SettingsVM] Failed to save setting '{key}': {ex.Message}");
        }
    }

    private void RestartDebounceTimer()
    {
        if (_isLoading)
            return;

        settingChangedDebounceTimer.Stop();
        settingChangedDebounceTimer.Start();
    }

    partial void OnBaseTextChanged(string value)
    {
        RestartDebounceTimer();
    }

    partial void OnWarnWhenNotUrlChanged(bool value)
    {
        RestartDebounceTimer();
    }

    partial void OnWarnWhenLikelyRedirectorChanged(bool value)
    {
        RestartDebounceTimer();
    }

    partial void OnHideMinimumSizeTextChanged(bool value)
    {
        RestartDebounceTimer();
    }

    partial void OnShowSaveBothButtonChanged(bool value)
    {
        RestartDebounceTimer();
    }

    partial void OnShowPrintButtonChanged(bool value)
    {
        RestartDebounceTimer();
    }

    partial void OnShowZipSaveOptionsChanged(bool value)
    {
        RestartDebounceTimer();
    }

    partial void OnUseAutoBrandsChanged(bool value)
    {
        RestartDebounceTimer();
    }

    partial void OnRecommendUsingBrandThemesChanged(bool value)
    {
        RestartDebounceTimer();
    }

    partial void OnQuickSaveLocationChanged(string value)
    {
        HasQuickSaveLocation = !string.IsNullOrWhiteSpace(value);
        RestartDebounceTimer();
    }

    partial void OnMinSizeScanDistanceScaleFactorChanged(double value)
    {
        RestartDebounceTimer();

        bool isMetric = RegionInfo.CurrentRegion.IsMetric;

        if (isMetric)
        {
            if (value == 1)
                MaxScanDistanceText = "Settings_ScanDistanceMeter".FormatLocalized(value);
            else
                MaxScanDistanceText = "Settings_ScanDistanceMeters".FormatLocalized(value);
        }
        else
        {
            if (value > 1)
            {
                MaxScanDistanceText = "Settings_ScanDistanceFeet".FormatLocalized(Math.Round(value * 3, 1));
            }
            else
            {
                MaxScanDistanceText = "Settings_ScanDistanceInches".FormatLocalized(Math.Round(value * 36, 0));
            }
        }
    }

    public string QrPaddingDescription => "Settings_PaddingModules".FormatLocalized(QrPaddingModules);

    public string QrPaddingSettingsDescription => BarcodeHelpers.IsSizeRecommendationAvailableForPadding(QrPaddingModules)
        ? "Settings_PrintSizingReliable".FormatLocalized(QrPaddingDescription)
        : "Settings_PrintSizingDisabled".FormatLocalized(QrPaddingDescription);

    partial void OnQrPaddingModulesChanged(double value)
    {
        RestartDebounceTimer();
    }

    [RelayCommand]
    private void GoHome()
    {
        if (NavigationService.CanGoBack && navigationHistoryItem is null)
        {
            NavigationService.GoBack();
            return;
        }

        if (backNavigationState is not null && navigationHistoryItem is null)
        {
            NavigationService.NavigateTo(backNavigationState.PageKey, backNavigationState.Parameter);
            return;
        }

        object? parameter = backNavigationState is null
            ? navigationHistoryItem
            : new MainNavigationParameter
            {
                Parameter = navigationHistoryItem,
                BackNavigationState = backNavigationState,
            };
        NavigationService.NavigateTo(typeof(MainViewModel).FullName!, parameter, clearNavigation: navigationHistoryItem is not null);
    }

    public void NavigateBack() => GoHome();

    [RelayCommand]
    private async Task BrowseQuickSaveLocation()
    {
        FolderPicker folderPicker = new()
        {
            SuggestedStartLocation = PickerLocationId.PicturesLibrary,
        };

        Window window = new();
        IntPtr windowHandle = WindowNative.GetWindowHandle(window);
        InitializeWithWindow.Initialize(folderPicker, windowHandle);

        StorageFolder folder = await folderPicker.PickSingleFolderAsync();

        if (folder is not null)
        {
            QuickSaveLocation = folder.Path;
        }
    }

    [RelayCommand]
    private void ClearQuickSaveLocation()
    {
        QuickSaveLocation = string.Empty;
    }

    [RelayCommand]
    private async Task RemoveSafeRedirectorDomain(string? domain)
    {
        string normalizedDomain = RedirectorWarningHelper.NormalizeHost(domain);
        if (normalizedDomain.Length == 0)
            return;

        for (int index = SafeRedirectorDomains.Count - 1; index >= 0; index--)
        {
            if (string.Equals(SafeRedirectorDomains[index], normalizedDomain, StringComparison.OrdinalIgnoreCase))
                SafeRedirectorDomains.RemoveAt(index);
        }

        await RedirectorWarningSettingsHelper.SaveSafeDomainsAsync(LocalSettingsService, SafeRedirectorDomains);
    }

    [RelayCommand]
    private async Task ClearSafeRedirectorDomains()
    {
        if (!HasSafeRedirectorDomains)
            return;

        SafeRedirectorDomains.Clear();
        await RedirectorWarningSettingsHelper.SaveSafeDomainsAsync(LocalSettingsService, SafeRedirectorDomains);
    }

    [RelayCommand]
    private static async Task ReviewApp()
    {
        _ = await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-windows-store://review/?ProductId=9NCH56G3RQFC"));
    }

    [RelayCommand]
    private static async Task OpenSimpleIconFileMaker()
    {
        _ = await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-windows-store://pdp/?ProductId=9NS1BM1FB99Z"));
    }

    [RelayCommand]
    private static async Task OpenTextGrab()
    {
        _ = await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-windows-store://pdp/?ProductId=9MZNKQJ7SL0B"));
    }

    private static string GetVersionDescription()
        => "Settings_AppVersion".FormatLocalized("AppDisplayName".GetLocalized(), AppVersionHelper.GetCurrentVersionString());

    [RelayCommand]
    private void GoToMoreInfo()
    {
        NavigationService.NavigateTo(typeof(AboutQrCodesWebViewModel).FullName!);
    }

    [RelayCommand]
    private async Task ExportSettings()
    {
        if (!ExportIncludeSettings && !ExportIncludeBrands && !ExportIncludeHistory)
        {
            ShowStatus("Settings_BackupNothingToExport".GetLocalized(), InfoBarSeverity.Warning);
            return;
        }

        if (ExportIncludeSettings)
        {
            settingChangedDebounceTimer.Stop();
            await SaveAllSettingsAsync();
        }

        try
        {
            FileSavePicker picker = new()
            {
                SuggestedFileName = $"SimpleQRBackup_{DateTime.Now:yyyyMMdd_HHmmss}",
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            };
            picker.FileTypeChoices.Add("FileType_ZipArchive".GetLocalized(), [".zip"]);

            IntPtr windowHandle = WindowNative.GetWindowHandle(App.MainWindow);
            InitializeWithWindow.Initialize(picker, windowHandle);

            StorageFile? zipFile = await picker.PickSaveFileAsync();
            if (zipFile is null)
                return;

            // imagePathMap: original absolute path → relative path inside the ZIP.
            Dictionary<string, string> imagePathMap = [];

            using MemoryStream zipStream = new();
            using (ZipArchive archive = new(zipStream, ZipArchiveMode.Create, leaveOpen: true))
            {
                if (ExportIncludeHistory)
                {
                    ObservableCollection<HistoryItem> historyItems = await HistoryStorageHelper.LoadHistoryAsync();
                    foreach (HistoryItem item in historyItems)
                    {
                        item.LogoImagePath = await BackupArchiveHelper.AddImageToArchiveAsync(
                            archive,
                            item.LogoImagePath,
                            imagePathMap,
                            "history",
                            item.CodesContent,
                            item.SavedDateTime);
                    }

                    string historyJson = JsonSerializer.Serialize(historyItems, HistoryJsonContext.Default.ObservableCollectionHistoryItem);
                    ZipArchiveEntry historyEntry = archive.CreateEntry("History.json", CompressionLevel.Fastest);
                    using StreamWriter historyWriter = new(historyEntry.Open(), leaveOpen: false);
                    await historyWriter.WriteAsync(historyJson);
                }

                if (ExportIncludeBrands)
                {
                    ObservableCollection<BrandItem> brandItems = await BrandStorageHelper.LoadBrandsAsync();
                    foreach (BrandItem brand in brandItems)
                    {
                        brand.LogoImagePath = await BackupArchiveHelper.AddImageToArchiveAsync(
                            archive,
                            brand.LogoImagePath,
                            imagePathMap,
                            "brand",
                            brand.Name,
                            brand.CreatedDateTime);
                    }

                    string brandsJson = JsonSerializer.Serialize(brandItems, BrandJsonContext.Default.ObservableCollectionBrandItem);
                    ZipArchiveEntry brandsEntry = archive.CreateEntry("Brands.json", CompressionLevel.Fastest);
                    using StreamWriter brandsWriter = new(brandsEntry.Open(), leaveOpen: false);
                    await brandsWriter.WriteAsync(brandsJson);
                }

                if (ExportIncludeSettings)
                {
                    Dictionary<string, string> settingsDict = [];
                    foreach (KeyValuePair<string, object> kvp in ApplicationData.Current.LocalSettings.Values)
                    {
                        if (kvp.Value is string strVal)
                            settingsDict[kvp.Key] = strVal;
                    }

                    string settingsJson = JsonSerializer.Serialize(settingsDict, HistoryJsonContext.Default.DictionaryStringString);
                    ZipArchiveEntry settingsEntry = archive.CreateEntry("LocalSettings.json", CompressionLevel.Fastest);
                    using StreamWriter settingsWriter = new(settingsEntry.Open(), leaveOpen: false);
                    await settingsWriter.WriteAsync(settingsJson);
                }
            }

            using IRandomAccessStream outputStream = await zipFile.OpenAsync(FileAccessMode.ReadWrite);
            outputStream.Size = 0;
            using Stream fileStream = outputStream.AsStreamForWrite();
            zipStream.Position = 0;
            await zipStream.CopyToAsync(fileStream);
            await fileStream.FlushAsync();

            ShowStatus("Settings_BackupExportComplete".GetLocalized(), InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Export failed: {ex.Message}");
            ShowStatus("Settings_BackupExportFailed".GetLocalized(), InfoBarSeverity.Error);
        }
    }

    [RelayCommand]
    private async Task ImportSettings()
    {
        try
        {
            FileOpenPicker picker = new()
            {
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            };
            picker.FileTypeFilter.Add(".zip");

            IntPtr windowHandle = WindowNative.GetWindowHandle(App.MainWindow);
            InitializeWithWindow.Initialize(picker, windowHandle);

            StorageFile? zipFile = await picker.PickSingleFileAsync();
            if (zipFile is null)
                return;

            StorageFolder localFolder = ApplicationData.Current.LocalFolder;

            using Stream zipStream = await zipFile.OpenStreamForReadAsync();
            using ZipArchive archive = new(zipStream, ZipArchiveMode.Read);

            // Extract images first so paths can be resolved when processing JSON.
            // zipRelPath (e.g. "images/history_20260413_170000_example_logo_001.png")
            // maps to a unique absolute local path for this import session.
            Dictionary<string, string> importedImagePaths = await BackupArchiveHelper.ExtractImagesAsync(archive, localFolder.Path);

            ZipArchiveEntry? historyEntry = archive.GetEntry("History.json");
            if (historyEntry is not null)
            {
                using StreamReader reader = new(historyEntry.Open());
                string historyJson = await reader.ReadToEndAsync();

                ObservableCollection<HistoryItem>? historyItems = JsonSerializer.Deserialize(historyJson, HistoryJsonContext.Default.ObservableCollectionHistoryItem);

                if (historyItems is not null)
                {
                    foreach (HistoryItem item in historyItems)
                        item.LogoImagePath = BackupArchiveHelper.ResolveImportedImagePath(item.LogoImagePath, importedImagePaths);

                    ObservableCollection<HistoryItem> existingHistory = await HistoryStorageHelper.LoadHistoryAsync();
                    ObservableCollection<HistoryItem> mergedHistory = BackupArchiveHelper.MergeHistory(existingHistory, historyItems);
                    await HistoryStorageHelper.SaveHistoryAsync(mergedHistory);
                }
            }

            ZipArchiveEntry? brandsEntry = archive.GetEntry("Brands.json");
            if (brandsEntry is not null)
            {
                using StreamReader reader = new(brandsEntry.Open());
                string brandsJson = await reader.ReadToEndAsync();

                ObservableCollection<BrandItem>? brandItems = JsonSerializer.Deserialize(brandsJson, BrandJsonContext.Default.ObservableCollectionBrandItem);

                if (brandItems is not null)
                {
                    foreach (BrandItem brand in brandItems)
                        brand.LogoImagePath = BackupArchiveHelper.ResolveImportedImagePath(brand.LogoImagePath, importedImagePaths);

                    ObservableCollection<BrandItem> existingBrands = await BrandStorageHelper.LoadBrandsAsync();
                    ObservableCollection<BrandItem> mergedBrands = BackupArchiveHelper.MergeBrands(existingBrands, brandItems);
                    await BrandStorageHelper.SaveBrandsAsync(mergedBrands);
                }
            }

            ZipArchiveEntry? settingsEntry = archive.GetEntry("LocalSettings.json");
            if (settingsEntry is not null)
            {
                using StreamReader reader = new(settingsEntry.Open());
                string settingsJson = await reader.ReadToEndAsync();
                Dictionary<string, string>? settingsDict = JsonSerializer.Deserialize(settingsJson, HistoryJsonContext.Default.DictionaryStringString);
                if (settingsDict is not null)
                {
                    foreach (KeyValuePair<string, string> kvp in settingsDict)
                        Windows.Storage.ApplicationData.Current.LocalSettings.Values[kvp.Key] = kvp.Value;
                }
            }

            await ReloadAllSettingsAsync();
            ShowStatus("Settings_BackupImportComplete".GetLocalized(), InfoBarSeverity.Success);
        }
        catch (InvalidDataException ex)
        {
            Debug.WriteLine($"Import failed: Invalid backup archive. {ex.Message}");
            ShowStatus("Settings_BackupInvalid".GetLocalized(), InfoBarSeverity.Error);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Import failed: {ex.Message}");
            ShowStatus("Settings_BackupImportFailed".GetLocalized(), InfoBarSeverity.Error);
        }
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        importExportStatusTimer.Stop();
        ImportExportStatusSeverity = severity;
        ImportExportStatusMessage = message;
        importExportStatusTimer.Start();
    }

    public async void OnNavigatedTo(object parameter)
    {
        Trace.WriteLine($"[SettingsVM] OnNavigatedTo started (parameter: {parameter?.GetType().Name ?? "null"})");
        await ReloadAllSettingsAsync();

        backNavigationState = null;
        navigationHistoryItem = null;

        object? effectiveParameter = parameter;
        if (parameter is MainNavigationParameter mainNavigationParameter)
        {
            backNavigationState = mainNavigationParameter.BackNavigationState;
            effectiveParameter = mainNavigationParameter.Parameter;
        }

        // Store the HistoryItem to pass back when returning to main page
        if (effectiveParameter is HistoryItem historyItem)
        {
            navigationHistoryItem = historyItem;
        }
        // For backward compatibility, also handle string parameter
        else if (effectiveParameter is string urlText && !string.IsNullOrWhiteSpace(urlText))
        {
            navigationHistoryItem = new HistoryItem { CodesContent = urlText };
        }
    }

    private async Task ReloadAllSettingsAsync()
    {
        _isLoading = true;
        try
        {
            await LoadSettingAsync(nameof(LaunchMode), async () =>
                LaunchMode = await LocalSettingsService.ReadSettingAsync<LaunchMode?>(nameof(LaunchMode)) ?? LaunchMode.CreatingQrCodes);

            await LoadSettingAsync(nameof(MultiLineCodeMode), async () =>
                MultiLineCodeMode = await LocalSettingsService.ReadSettingAsync<MultiLineCodeMode>(nameof(MultiLineCodeMode)));

            await LoadSettingAsync(nameof(BaseText), async () =>
                BaseText = await LocalSettingsService.ReadSettingAsync<string>(nameof(BaseText)) ?? string.Empty);

            await LoadSettingAsync(nameof(WarnWhenNotUrl), async () =>
                WarnWhenNotUrl = await LocalSettingsService.ReadSettingAsync<bool?>(nameof(WarnWhenNotUrl)) ?? true);

            await LoadSettingAsync(nameof(WarnWhenLikelyRedirector), async () =>
                WarnWhenLikelyRedirector = await RedirectorWarningSettingsHelper.ReadWarningEnabledAsync(LocalSettingsService));

            await LoadSettingAsync(nameof(SafeRedirectorDomains), async () =>
                ReplaceSafeRedirectorDomains(await RedirectorWarningSettingsHelper.ReadSafeDomainsAsync(LocalSettingsService)));

            await LoadSettingAsync(nameof(HideMinimumSizeText), async () =>
                HideMinimumSizeText = await LocalSettingsService.ReadSettingAsync<bool>(nameof(HideMinimumSizeText)));

            await LoadSettingAsync(nameof(ShowSaveBothButton), async () =>
                ShowSaveBothButton = await LocalSettingsService.ReadSettingAsync<bool>(nameof(ShowSaveBothButton)));

            await LoadSettingAsync(nameof(ShowPrintButton), async () =>
                ShowPrintButton = await LocalSettingsService.ReadSettingAsync<bool?>(nameof(ShowPrintButton)) ?? false);

            await LoadSettingAsync(nameof(ShowZipSaveOptions), async () =>
                ShowZipSaveOptions = await LocalSettingsService.ReadSettingAsync<bool?>(nameof(ShowZipSaveOptions)) ?? true);

            await LoadSettingAsync(nameof(MinSizeScanDistanceScaleFactor), async () =>
            {
                MinSizeScanDistanceScaleFactor = await LocalSettingsService.ReadSettingAsync<double>(nameof(MinSizeScanDistanceScaleFactor));
                if (MinSizeScanDistanceScaleFactor < 0.35)
                {
                    MinSizeScanDistanceScaleFactor = 1;
                    await LocalSettingsService.SaveSettingAsync(nameof(MinSizeScanDistanceScaleFactor), MinSizeScanDistanceScaleFactor);
                }
            });

            await LoadSettingAsync(nameof(QrPaddingModules), async () =>
            {
                double? storedQrPaddingModules = await LocalSettingsService.ReadSettingAsync<double?>(nameof(QrPaddingModules));
                double normalizedQrPaddingModules = BarcodeHelpers.NormalizeQrPaddingModules(storedQrPaddingModules ?? 2.0);
                QrPaddingModules = normalizedQrPaddingModules;

                if (!storedQrPaddingModules.HasValue || storedQrPaddingModules.Value != normalizedQrPaddingModules)
                    await LocalSettingsService.SaveSettingAsync(nameof(QrPaddingModules), normalizedQrPaddingModules);
            });

            await LoadSettingAsync(nameof(QuickSaveLocation), async () =>
                QuickSaveLocation = await LocalSettingsService.ReadSettingAsync<string>(nameof(QuickSaveLocation)) ?? string.Empty);

            await LoadSettingAsync(nameof(UseAutoBrands), async () =>
                UseAutoBrands = await LocalSettingsService.ReadSettingAsync<bool>(nameof(UseAutoBrands)));

            await LoadSettingAsync(nameof(RecommendUsingBrandThemes), async () =>
                RecommendUsingBrandThemes = await LocalSettingsService.ReadSettingAsync<bool?>(nameof(RecommendUsingBrandThemes)) ?? true);

            await LoadSettingAsync(nameof(BrandUrlMissingBehavior), async () =>
                BrandUrlMissingBehavior = await LocalSettingsService.ReadSettingAsync<BrandUrlMissingBehavior?>(nameof(BrandUrlMissingBehavior)) ?? BrandUrlMissingBehavior.Warn);

            await LoadSettingAsync(nameof(BrandUrlMismatchBehavior), async () =>
                BrandUrlMismatchBehavior = await LocalSettingsService.ReadSettingAsync<BrandUrlMismatchBehavior?>(nameof(BrandUrlMismatchBehavior)) ?? BrandUrlMismatchBehavior.Warn);

            await LoadSettingAsync("DefaultForegroundColor", async () =>
            {
                string? hex = await LocalSettingsService.ReadSettingAsync<string>("DefaultForegroundColor");
                DefaultForegroundColor = hex is not null ? HexToColor(hex) : null;
            });

            await LoadSettingAsync("DefaultBackgroundColor", async () =>
            {
                string? hex = await LocalSettingsService.ReadSettingAsync<string>("DefaultBackgroundColor");
                DefaultBackgroundColor = hex is not null ? HexToColor(hex) : null;
            });

            await LoadSettingAsync("DefaultErrorCorrection", async () =>
                DefaultErrorCorrection = await LocalSettingsService.ReadSettingAsync<string>("DefaultErrorCorrection"));

            await LoadSettingAsync("DefaultFramePreset", async () =>
                DefaultFramePresetValue = await LocalSettingsService.ReadSettingAsync<QrFramePreset?>("DefaultFramePreset"));

            await _themeSelectorService.RefreshThemeAsync();
            ElementTheme = _themeSelectorService.Theme;
        }
        finally
        {
            _isLoading = false;
            Trace.WriteLine("[SettingsVM] Settings loaded");
        }
    }

    private static async Task LoadSettingAsync(string key, Func<Task> loadAction)
    {
        try
        {
            Trace.WriteLine($"[SettingsVM] Loading '{key}'");
            await loadAction();
        }
        catch (Exception ex)
        {
            Trace.TraceError($"[SettingsVM] Failed to load setting '{key}': {ex.Message}");
        }
    }

    private void ReplaceSafeRedirectorDomains(IEnumerable<string> domains)
    {
        SafeRedirectorDomains.Clear();
        foreach (string domain in domains)
            SafeRedirectorDomains.Add(domain);
    }

    public async void OnNavigatedFrom()
    {
        Trace.WriteLine($"[SettingsVM] OnNavigatedFrom (debounce pending: {settingChangedDebounceTimer.IsEnabled})");
        if (settingChangedDebounceTimer.IsEnabled)
        {
            settingChangedDebounceTimer.Stop();
            await SaveAllSettingsAsync();
        }
    }
}