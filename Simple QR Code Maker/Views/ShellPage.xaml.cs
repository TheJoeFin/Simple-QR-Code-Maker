using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Simple_QR_Code_Maker.Contracts.ViewModels;
using Simple_QR_Code_Maker.Controls;
using Simple_QR_Code_Maker.Core.Services;
using Simple_QR_Code_Maker.Helpers;
using Simple_QR_Code_Maker.Models;
using Simple_QR_Code_Maker.ViewModels;
using System.Diagnostics;
using Windows.ApplicationModel.DataTransfer;

namespace Simple_QR_Code_Maker.Views;

public sealed partial class ShellPage : Page
{
    private const string AppStoreUrl = "https://apps.microsoft.com/detail/9nch56g3rqfc";

    private readonly DispatcherTimer titleBarSearchTimer = new()
    {
        Interval = TimeSpan.FromMilliseconds(250)
    };
    private bool isTitleBarConfigured;
    private bool isSyncingNavItem;
    private CrashReport? crashReport;

    public ShellViewModel ViewModel
    {
        get;
    }

    public ShellPage(ShellViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        AppTitleBar.BackRequested += (_, _) => ViewModel.BackCommand.Execute(null);
        ViewModel.NavigationService.Frame = NavigationFrame;

        App.MainWindow.Closed += MainWindow_Closed;
        ViewModel.NavigationService.Navigated += NavigationService_Navigated;
        titleBarSearchTimer.Tick += TitleBarSearchTimer_Tick;
        Loaded += ShellPage_Loaded;
    }

    private void ShellPage_Loaded(object sender, RoutedEventArgs e)
        => ConfigureTitleBar();

    public async Task OfferCrashReportAsync()
    {
        crashReport = await Task.Run(CrashReporting.GetReportToOffer);
        CrashReportBar.IsOpen = crashReport is not null;
    }

    private async void ReviewCrashReportButton_Click(object sender, RoutedEventArgs e)
    {
        if (crashReport is null)
            return;

        CrashReportDialog dialog = new(crashReport)
        {
            XamlRoot = XamlRoot
        };
        await dialog.ShowThemedAsync();

        CrashReportBar.IsOpen = false;
        crashReport.Delete();
    }

    private void CrashReportBar_Closed(InfoBar sender, InfoBarClosedEventArgs args)
    {
        if (args.Reason == InfoBarCloseReason.CloseButton)
            crashReport?.Delete();
    }

    public void ConfigureTitleBar()
    {
        if (isTitleBarConfigured)
            return;

        AppTitleBar.Title = App.MainWindow.Title;
        if (AppTitleBar.XamlRoot is not null)
            TryConfigureTitleBar();
    }

    private void TryConfigureTitleBar()
    {
        if (isTitleBarConfigured || App.MainWindow.Content != this)
            return;

        App.MainWindow.SetTitleBar(AppTitleBar);
        isTitleBarConfigured = true;
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        titleBarSearchTimer.Stop();
        titleBarSearchTimer.Tick -= TitleBarSearchTimer_Tick;
        ViewModel.NavigationService.Navigated -= NavigationService_Navigated;
        Loaded -= ShellPage_Loaded;

        try
        {
            if (NavigationFrame.GetPageViewModel() is INavigationAware navigationAware)
            {
                navigationAware.OnNavigatedFrom();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"❌ MainWindow_Closed error: {ex}");
        }

        // Force a clean process exit to prevent the WinRT XAML runtime's
        // internal teardown from throwing native stowed exceptions (0xc000027b).
        // This is a known WinUI 3 issue where the XAML teardown sequence
        // accesses disposed objects regardless of app-level cleanup.
        Environment.Exit(0);
    }

    private void TitleBarSearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
            return;

        titleBarSearchTimer.Stop();

        if (string.IsNullOrWhiteSpace(sender.Text))
        {
            ViewModel.ClearTitleBarSearch();
            return;
        }

        titleBarSearchTimer.Start();
    }

    private async void TitleBarSearchTimer_Tick(object? sender, object e)
    {
        //titleBarSearchTimer.Stop();
        //await ViewModel.RefreshTitleBarSearchResultsAsync(TitleBarSearchBox.Text);
    }

    private void TitleBarSearchBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is TitleBarSearchResult searchResult)
            sender.Text = searchResult.Title;
    }

    private async void TitleBarSearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        TitleBarSearchResult? selectedResult = args.ChosenSuggestion as TitleBarSearchResult
            ?? ViewModel.TitleBarSearchResults.FirstOrDefault();

        if (selectedResult is null)
            return;

        await ViewModel.ApplyTitleBarSearchResultAsync(selectedResult);
        ClearTitleBarSearchBox();
    }

    private void ClearTitleBarSearchBox()
    {
        //titleBarSearchTimer.Stop();
        //TitleBarSearchBox.Text = string.Empty;
        ViewModel.ClearTitleBarSearch();
    }

    private void NavigationService_Navigated(object sender, NavigationEventArgs e)
    {
        ClearTitleBarSearchBox();
        SyncNavViewSelection();
    }

    private void SyncNavViewSelection()
    {
        isSyncingNavItem = true;
        try
        {
            NavView.SelectedItem = NavigationFrame.GetPageViewModel() switch
            {
                MainViewModel => MakeCodesNavItem,
                DecodingViewModel => ReadCodesNavItem,
                SettingsViewModel => SettingsNavItem,
                _ => NavView.SelectedItem,
            };
        }
        finally
        {
            isSyncingNavItem = false;
        }
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (isSyncingNavItem)
            return;

        switch (args.SelectedItem)
        {
            case NavigationViewItem { Tag: "Make" }:
                ViewModel.NavigationService.NavigateTo(typeof(MainViewModel).FullName!, clearNavigation: true);
                break;

            case NavigationViewItem { Tag: "Read" }:
                ViewModel.NavigationService.NavigateTo(typeof(DecodingViewModel).FullName!, clearNavigation: true);
                break;

            case NavigationViewItem { Tag: "Settings" }:
                if (NavigationFrame.GetPageViewModel() is MainViewModel mainViewModel)
                    mainViewModel.GoToSettingsCommand.Execute(null);
                else
                    ViewModel.NavigationService.NavigateTo(typeof(SettingsViewModel).FullName!);
                break;
        }
    }

    private void NavView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        switch (args.InvokedItemContainer)
        {
            case NavigationViewItem { Tag: "Faq" }:
                HandleFaqToggle();
                break;

            case NavigationViewItem { Tag: "History" }:
                HandleHistoryToggle();
                break;

            case NavigationViewItem { Tag: "Share" }:
                HandleShareToggle();
                break;
        }
    }

    private void HandleFaqToggle()
    {
        switch (NavigationFrame.GetPageViewModel())
        {
            case MainViewModel mainVm:
                mainVm.ToggleFaqPaneOpenCommand.Execute(null);
                break;
            case DecodingViewModel decodingVm:
                decodingVm.ToggleFaqPaneOpenCommand.Execute(null);
                break;
        }
    }

    private void HandleHistoryToggle()
    {
        switch (NavigationFrame.GetPageViewModel())
        {
            case MainViewModel mainVm:
                mainVm.ToggleHistoryPaneOpenCommand.Execute(null);
                mainVm.MarkHistoryButtonUsedCommand.Execute(null);
                break;
            case DecodingViewModel decodingVm:
                decodingVm.ToggleDecodingHistoryPaneOpenCommand.Execute(null);
                break;
        }
    }

    private void HandleShareToggle()
    {
        bool hasContent = TryGetShareContent(out _, out _);
        ShareContentMenuItem.Visibility = hasContent ? Visibility.Visible : Visibility.Collapsed;
        ShareErrorBar.IsOpen = false;

        if (!hasContent)
        {
            ViewModel.IsShareOpen = !ViewModel.IsShareOpen;
            return;
        }

        FlyoutBase.ShowAttachedFlyout(ShareNavItem);
    }

    private bool TryGetShareContent(out List<BarcodeImageItem> codes, out string decodedText)
    {
        codes = [];
        decodedText = string.Empty;

        switch (NavigationFrame.GetPageViewModel())
        {
            case MainViewModel mainVm when mainVm.CanSaveImage && mainVm.HasRequestedCodes:
                codes = [.. mainVm.QrCodeBitmaps.Where(ShareHelper.CanShareQrCode)];
                return codes.Count > 0;
            case DecodingViewModel { IsLoading: false, CurrentDecodingItem: not null } decodingVm:
                decodedText = string.Join(Environment.NewLine,
                    decodingVm.CurrentDecodingItem.CodeBorders
                        .Select(border => border.BorderInfo.Text)
                        .Where(text => !string.IsNullOrWhiteSpace(text)));
                return !string.IsNullOrWhiteSpace(decodedText);
            default:
                return false;
        }
    }

    private async void ShareContentMenuItem_Click(object sender, RoutedEventArgs e)
    {
        ShareErrorBar.IsOpen = false;

        if (!TryGetShareContent(out List<BarcodeImageItem> codes, out string decodedText))
        {
            ShareContentMenuItem.Visibility = Visibility.Collapsed;
            ViewModel.IsShareOpen = true;
            return;
        }

        ViewModel.IsShareOpen = false;

        try
        {
            if (codes.Count > 0)
            {
                await ShareHelper.ShareQrCodesAsync(codes);
                WeakReferenceMessenger.Default.Send(new SaveHistoryMessage());
            }
            else
            {
                ShareHelper.ShareDecodedText(decodedText);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to share content: {ex}");
            ShareErrorBar.Message = ex.Message;
            ShareErrorBar.IsOpen = true;
        }
    }

    private void ShareAppMenuItem_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.IsShareOpen = !ViewModel.IsShareOpen;
    }

    private void CopyLinkButton_Click(object sender, RoutedEventArgs e)
    {
        DataPackage dataPackage = new();
        dataPackage.SetText(AppStoreUrl);
        Clipboard.SetContent(dataPackage);
    }

    private async void VisitLinkButton_Click(object sender, RoutedEventArgs e)
    {
        _ = await Windows.System.Launcher.LaunchUriAsync(new Uri(AppStoreUrl));
    }

    private void CtrlF_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        //TitleBarSearchBox.Focus(FocusState.Programmatic);
    }
}
