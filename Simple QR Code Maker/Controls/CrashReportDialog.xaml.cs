using Microsoft.UI.Xaml.Controls;
using Simple_QR_Code_Maker.Core.Services;
using Simple_QR_Code_Maker.Helpers;
using System.Diagnostics;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace Simple_QR_Code_Maker.Controls;

public sealed partial class CrashReportDialog : ContentDialog
{
    private readonly CrashReport report;

    public CrashReportDialog(CrashReport report)
    {
        this.report = report;
        InitializeComponent();
        ReportTextBox.Text = report.Text;
    }

    private async void EmailButton_Click(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        ContentDialogButtonClickDeferral deferral = args.GetDeferral();
        try
        {
            Uri link = report.CreateEmailLink(FeedbackDialog.Email, "CrashReport_EmailSubject".GetLocalized());
            if (!await Launcher.LaunchUriAsync(link))
            {
                // Keep the dialog open so that the report can still be copied.
                args.Cancel = true;
                ShowStatus("CrashReport_EmailFailed".FormatLocalized(FeedbackDialog.Email), InfoBarSeverity.Error);
            }
        }
        finally
        {
            deferral.Complete();
        }
    }

    private void CopyButton_Click(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        args.Cancel = true;
        try
        {
            DataPackage dataPackage = new();
            dataPackage.SetText(report.Text);
            Clipboard.SetContent(dataPackage);
            ShowStatus("Feedback_CopyDone".GetLocalized(), InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            // Another program can hold the clipboard open.
            Debug.WriteLine($"Failed to copy the crash report: {ex}");
            ShowStatus("CrashReport_CopyFailed".GetLocalized(), InfoBarSeverity.Error);
        }
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Message = message;
        StatusBar.Severity = severity;
        StatusBar.IsOpen = true;
    }
}
