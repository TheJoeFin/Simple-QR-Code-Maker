using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Simple_QR_Code_Maker.Contracts.Services;
using Simple_QR_Code_Maker.Contracts.ViewModels;
using Simple_QR_Code_Maker.Helpers;
using Simple_QR_Code_Maker.Models;
using Simple_QR_Code_Maker.ViewModels;
using System.Diagnostics.CodeAnalysis;

namespace Simple_QR_Code_Maker.Services;

// For more information on navigation between pages see
// https://github.com/microsoft/TemplateStudio/blob/main/docs/WinUI/navigation.md
public class NavigationService : INavigationService
{
    private readonly IPageService _pageService;
    // Last state of each page that was left, by page key. Pages are recreated on every
    // navigation and release their images when left, so only this lightweight state is kept.
    private readonly Dictionary<string, object?> _savedPageStates = [];
    private object? _lastParameterUsed;
    private Frame? _frame;

    public event NavigatedEventHandler? Navigated;

    public Frame? Frame
    {
        get
        {
            if (_frame == null)
            {
                _frame = App.MainWindow.Content as Frame;
                RegisterFrameEvents();
            }

            return _frame;
        }

        set
        {
            UnregisterFrameEvents();
            _frame = value;
            RegisterFrameEvents();
        }
    }

    [MemberNotNullWhen(true, nameof(Frame), nameof(_frame))]
    public bool CanGoBack => Frame != null && Frame.CanGoBack;

    public NavigationService(IPageService pageService)
    {
        _pageService = pageService;
    }

    private void RegisterFrameEvents()
    {
        _frame?.Navigated += OnNavigated;
    }

    private void UnregisterFrameEvents()
    {
        _frame?.Navigated -= OnNavigated;
    }

    public object? GetSavedPageState(string pageKey) => _savedPageStates.GetValueOrDefault(pageKey);

    // Must run before navigating, because OnNavigatedFrom clears the page's state.
    private void SavePageState(object? viewModel)
    {
        if (viewModel is INavigationStateProvider stateProvider)
            _savedPageStates[viewModel.GetType().FullName!] = stateProvider.CreateNavigationState();
    }

    public bool GoBack()
    {
        if (CanGoBack)
        {
            object? vmBeforeNavigation = _frame.GetPageViewModel();
            SavePageState(vmBeforeNavigation);
            _frame.GoBack();
            if (vmBeforeNavigation is INavigationAware navigationAware)
            {
                navigationAware.OnNavigatedFrom();
            }

            return true;
        }

        return false;
    }

    public bool NavigateTo(string pageKey, object? parameter = null, bool clearNavigation = false)
    {
        Type pageType = _pageService.GetPageType(pageKey);

        if (_frame != null && (_frame.Content?.GetType() != pageType || (parameter != null && !parameter.Equals(_lastParameterUsed))))
        {
            _frame.Tag = clearNavigation;
            object? vmBeforeNavigation = _frame.GetPageViewModel();
            SavePageState(vmBeforeNavigation);
            parameter ??= GetSavedPageState(pageKey);
            if (pageKey == typeof(SpreadsheetImportViewModel).FullName!
                && parameter is SpreadsheetImportNavigationData spreadsheetImportNavigationData
                && vmBeforeNavigation is INavigationStateProvider)
            {
                spreadsheetImportNavigationData.BackNavigationState = new NavigationRestoreState
                {
                    PageKey = vmBeforeNavigation.GetType().FullName!,
                    Parameter = GetSavedPageState(vmBeforeNavigation.GetType().FullName!),
                };
            }

            bool navigated = _frame.Navigate(pageType, parameter);
            if (navigated)
            {
                _lastParameterUsed = parameter;
                if (vmBeforeNavigation is INavigationAware navigationAware)
                {
                    navigationAware.OnNavigatedFrom();
                }
            }

            return navigated;
        }

        return false;
    }

    public async Task<bool> ShowAsModal(string pageKey, object? parameter = null)
    {
        if (_frame is null)
            return false;

        Type pageType = _pageService.GetPageType(pageKey);
        Frame tempFrame = new();

        object? vmBeforeNavigation = tempFrame.GetPageViewModel();
        bool navigated = tempFrame.Navigate(pageType, parameter);
        if (navigated && vmBeforeNavigation is INavigationAware navigationAware)
            navigationAware.OnNavigatedFrom();

        ContentDialog wrapper = new()
        {
            XamlRoot = _frame.XamlRoot,
            Content = tempFrame,
            PrimaryButtonText = "Done"
        };

        try
        {
            ContentDialogResult result = await wrapper.ShowThemedAsync();
        }
        catch
        {
            return false;
        }
        return true;
    }

    private void OnNavigated(object sender, NavigationEventArgs e)
    {
        if (sender is not Frame frame)
            return;

        CrashReporting.AddAction($"Opened {e.SourcePageType.Name}");
        bool clearNavigation = (bool)frame.Tag;
        if (clearNavigation)
        {
            frame.BackStack.Clear();
        }

        object? viewModel = frame.GetPageViewModel();

        // State is saved once per page type, so an older entry of the same page would come back
        // with the newer entry's state. Keep only the newest entry of pages that save state.
        if (e.NavigationMode == NavigationMode.New && viewModel is INavigationStateProvider)
            RemoveBackStackEntries(frame, e.SourcePageType);

        if (viewModel is INavigationAware navigationAware)
        {
            // The back stack holds the parameter from when the page was first opened, which is
            // older than the state it was left in.
            object? savedState = e.NavigationMode == NavigationMode.Back
                ? GetSavedPageState(viewModel.GetType().FullName!)
                : null;
            navigationAware.OnNavigatedTo(savedState ?? e.Parameter);
        }

        Navigated?.Invoke(sender, e);
    }

    private static void RemoveBackStackEntries(Frame frame, Type pageType)
    {
        for (int index = frame.BackStack.Count - 1; index >= 0; index--)
        {
            if (frame.BackStack[index].SourcePageType == pageType)
                frame.BackStack.RemoveAt(index);
        }
    }
}
