using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Simple_QR_Code_Maker.Contracts.Services;

public interface INavigationService
{
    event NavigatedEventHandler Navigated;

    bool CanGoBack
    {
        get;
    }

    Frame? Frame
    {
        get; set;
    }

    /// <summary>
    /// Navigates to a page. When <paramref name="parameter"/> is null, the page gets back the
    /// state it had when it was last left, if any, so switching pages does not lose work.
    /// </summary>
    bool NavigateTo(string pageKey, object? parameter = null, bool clearNavigation = false);

    /// <summary>
    /// Gets the state a page had when it was last left during this session, or null.
    /// The result can be passed to <see cref="NavigateTo"/> as that page's parameter.
    /// </summary>
    object? GetSavedPageState(string pageKey);

    Task<bool> ShowAsModal(string pageKey, object? parameter = null);

    bool GoBack();
}
