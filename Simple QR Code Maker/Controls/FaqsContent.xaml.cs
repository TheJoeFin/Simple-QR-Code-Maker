using Microsoft.UI.Xaml.Controls;
using Simple_QR_Code_Maker.Contracts.Services;
using Simple_QR_Code_Maker.Models;
using Simple_QR_Code_Maker.ViewModels;
using Windows.System;

namespace Simple_QR_Code_Maker.Controls;

public sealed partial class FaqsContent : UserControl
{
    public FaqsContentViewModel ViewModel { get; } = new(App.GetService<INavigationService>());

    /// <summary>
    /// The request that caused this control to be created. A lazily loaded pane is not yet
    /// listening when that message is sent, so the page passes it in here.
    /// </summary>
    public RequestPaneChange? InitialRequest
    {
        get;
        set
        {
            field = value;
            if (value is not null)
                ViewModel.ApplyRequest(value);
        }
    }

    public FaqsContent()
    {
        InitializeComponent();
        DataContext = ViewModel;
    }

    private async void IconAndTextButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        _ = await Launcher.LaunchUriAsync(new Uri("mailto:joe@joefinapps.com"));
    }

    private async void FaqActionButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if (sender is HyperlinkButton { Tag: FaqItem faqItem })
            await ViewModel.ActivateFeatureAsync(faqItem);
    }
}
