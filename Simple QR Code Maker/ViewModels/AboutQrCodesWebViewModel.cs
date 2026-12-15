using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Microsoft.Web.WebView2.Core;

using Simple_QR_Code_Maker.Contracts.Services;
using Simple_QR_Code_Maker.Contracts.ViewModels;

namespace Simple_QR_Code_Maker.ViewModels;

// TODO: Review best practices and distribution guidelines for WebView2.
// https://docs.microsoft.com/microsoft-edge/webview2/get-started/winui
// https://docs.microsoft.com/microsoft-edge/webview2/concepts/developer-guide
// https://docs.microsoft.com/microsoft-edge/webview2/concepts/distribution
public partial class AboutQrCodesWebViewModel : ObservableRecipient, INavigationAware
{
    [ObservableProperty]
    public partial Uri Source { get; set; } = GetArticleUri(CultureInfo.CurrentUICulture);

    [ObservableProperty]
    public partial bool IsLoading { get; set; } = true;

    [ObservableProperty]
    public partial bool HasFailures { get; set; }
    // Only languages whose article title is known; others (and any unlisted language) use English.
    private static readonly Dictionary<string, string> ArticleByLanguage = new(StringComparer.OrdinalIgnoreCase)
    {
        ["es"] = "https://es.wikipedia.org/wiki/C%C3%B3digo_QR",
        ["pt"] = "https://pt.wikipedia.org/wiki/C%C3%B3digo_QR",
        ["fr"] = "https://fr.wikipedia.org/wiki/Code_QR",
        ["de"] = "https://de.wikipedia.org/wiki/QR-Code",
        ["ja"] = "https://ja.wikipedia.org/wiki/QR%E3%82%B3%E3%83%BC%E3%83%89",
        ["zh"] = "https://zh.wikipedia.org/wiki/QR碼",
        ["hi"] = "https://hi.wikipedia.org/wiki/क्यूआर_कोड",
        ["ar"] = "https://ar.wikipedia.org/wiki/رمز_استجابة_سريعة",
    };

    internal static Uri GetArticleUri(CultureInfo culture)
    {
        string url = ArticleByLanguage.TryGetValue(culture.TwoLetterISOLanguageName, out string? localized)
            ? localized
            : "https://en.wikipedia.org/wiki/QR_code";
        return new Uri(url);
    }

    public IWebViewService WebViewService { get; }

    public INavigationService NavigationService { get; }

    public AboutQrCodesWebViewModel(IWebViewService webViewService, INavigationService navigationService)
    {
        WebViewService = webViewService;
        NavigationService = navigationService;
    }

    [RelayCommand]
    private void GoHome()
    {
        NavigationService.NavigateTo(typeof(SettingsViewModel).FullName!);
    }

    [RelayCommand]
    private async Task OpenInBrowser()
    {
        if (WebViewService.Source != null)
        {
            await Windows.System.Launcher.LaunchUriAsync(WebViewService.Source);
        }
    }

    [RelayCommand]
    private void Reload()
    {
        WebViewService.Reload();
    }

    [RelayCommand(CanExecute = nameof(BrowserCanGoForward))]
    private void BrowserForward()
    {
        if (WebViewService.CanGoForward)
        {
            WebViewService.GoForward();
        }
    }

    private bool BrowserCanGoForward()
    {
        return WebViewService.CanGoForward;
    }

    [RelayCommand(CanExecute = nameof(BrowserCanGoBack))]
    private void BrowserBack()
    {
        if (WebViewService.CanGoBack)
        {
            WebViewService.GoBack();
        }
    }

    private bool BrowserCanGoBack()
    {
        return WebViewService.CanGoBack;
    }

    public void OnNavigatedTo(object parameter)
    {
        WebViewService.NavigationCompleted += OnNavigationCompleted;
    }

    public void OnNavigatedFrom()
    {
        WebViewService.UnregisterEvents();
        WebViewService.NavigationCompleted -= OnNavigationCompleted;
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2WebErrorStatus webErrorStatus)
    {
        IsLoading = false;
        BrowserBackCommand.NotifyCanExecuteChanged();
        BrowserForwardCommand.NotifyCanExecuteChanged();

        if (webErrorStatus != default)
        {
            HasFailures = true;
        }
    }

    [RelayCommand]
    private void OnRetry()
    {
        HasFailures = false;
        IsLoading = true;
        WebViewService?.Reload();
    }
}
