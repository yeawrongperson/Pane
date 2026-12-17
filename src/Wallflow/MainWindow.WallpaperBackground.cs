using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Wallflow.Core;

namespace Wallflow;

public sealed partial class MainWindow
{
    private void UpdateWallpaperBackgroundControls(string? value)
    {
        WallpaperBackgroundPicker.Color = MonitorShellRenderer.GetBackgroundColor(value);
        UpdateWallpaperBackgroundSwatch(value);
    }

    private void UpdateWallpaperBackgroundSwatch(string? value)
    {
        var color = WallpaperBackgroundColor.Normalize(value);
        WallpaperBackgroundSwatch.Background = MonitorShellRenderer.CreateBackgroundBrush(color);
        ToolTipService.SetToolTip(WallpaperBackgroundButton, $"Wallpaper background: {color}");
        AutomationProperties.SetName(WallpaperBackgroundButton, $"Wallpaper background color, {color}");
    }

    private void WallpaperBackgroundPicker_ColorChanged(ColorPicker sender, ColorChangedEventArgs args)
    {
        if (_updatingEditor || _selected is null || EditorWallpaperMode == WallpaperMode.Live) return;
        var value = $"#{args.NewColor.R:X2}{args.NewColor.G:X2}{args.NewColor.B:X2}";
        Profile(_selected).BackgroundColor = value;
        UpdateWallpaperBackgroundSwatch(value);
        UpdateWallpaperPreviewBackground();
        // Change only the matte while dragging the picker; keep the decoded thumbnails.
        foreach (var card in MonitorCanvas.Children.OfType<Grid>())
            if (card.Tag is MonitorInfo monitor && monitor.Id == _selected.Id &&
                card.Children.FirstOrDefault() is FrameworkElement shell)
                MonitorShellRenderer.SetBackground(shell, value);
    }

    private void UpdateWallpaperPreviewBackground()
    {
        var value = _selected is not null && WallpaperPreview.Source is not null && EditorWallpaperMode != WallpaperMode.Live
            ? Profile(_selected).BackgroundColor : WallpaperBackgroundColor.Default;
        var brush = MonitorShellRenderer.CreateBackgroundBrush(value);
        WallpaperPreviewSurface.Background = brush;
        WallpaperPreviewViewport.Background = brush;
    }

    private void ResetWallpaperBackground_Click(object sender, RoutedEventArgs args)
        => WallpaperBackgroundPicker.Color = MonitorShellRenderer.GetBackgroundColor(WallpaperBackgroundColor.Default);

    private async void WallpaperBackgroundFlyout_Closed(object sender, object args)
    {
        await SaveSetupStateAsync();
        if (SetupPanel.Visibility == Visibility.Visible) RenderSetupCards();
    }
}
