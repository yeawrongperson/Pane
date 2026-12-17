using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using WinRT.Interop;
using Forms = System.Windows.Forms;

namespace Wallflow;

public sealed partial class MainWindow
{
    private async void Diagnostics_Click(object sender, RoutedEventArgs args)
    {
        PaneMenuButton.Flyout?.Hide();
        await Task.Yield();
        if (_exitRequested) return;
        var report = PaneDiagnostics.BuildReport();
        var text = new TextBox
        {
            Text = report,
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 290,
            MaxHeight = 415
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(text, "Pane diagnostics report");
        ScrollViewer.SetVerticalScrollBarVisibility(text, ScrollBarVisibility.Auto);
        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = "Pane diagnostics",
            Content = text,
            PrimaryButtonText = "Copy report",
            SecondaryButtonText = "Save report",
            CloseButtonText = "Close"
        };
        dialog.Resources["ContentDialogMaxWidth"] = 740d;
        var result = await dialog.ShowAsync();
        try
        {
            if (result == ContentDialogResult.Primary)
            {
                var data = new DataPackage();
                data.SetText(report);
                Clipboard.SetContent(data);
                Clipboard.Flush();
                ShowSetupStatus("Diagnostics copied", showUndo: false);
            }
            else if (result == ContentDialogResult.Secondary)
            {
                using var picker = new Forms.SaveFileDialog
                {
                    Title = "Save Pane diagnostics",
                    FileName = "Pane-diagnostics.txt",
                    Filter = "Text file|*.txt",
                    DefaultExt = "txt",
                    RestoreDirectory = true
                };
                if (picker.ShowDialog(new PickerOwner(WindowNative.GetWindowHandle(this))) == Forms.DialogResult.OK)
                {
                    await File.WriteAllTextAsync(picker.FileName, report);
                    if (!_exitRequested) ShowSetupStatus("Diagnostics saved", showUndo: false);
                }
            }
        }
        catch (Exception exception) when (exception is COMException or Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            PaneDiagnostics.Failure("Sharing the diagnostics report", exception);
            if (!_exitRequested) ShowSetupStatus("Pane couldn't copy or save diagnostics", showUndo: false);
        }
    }
}
