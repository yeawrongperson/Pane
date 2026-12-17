using Microsoft.UI.Windowing;
using Windows.Graphics;

namespace Wallflow;

public sealed partial class MainWindow
{
    private const int MinimumClientWidth = 1000;
    private const int MinimumClientHeight = 760;

    private void InitializeWindowSizing()
    {
        if (RootGrid.XamlRoot is { } root)
            root.Changed += (_, _) => UpdateWindowSizeConstraints();
        MainContentLayout.SizeChanged += (_, _) => UpdateWindowSizeConstraints();
        UpdateWindowSizeConstraints();
    }

    private void UpdateWindowSizeConstraints()
    {
        if (_appWindow.Presenter is not OverlappedPresenter presenter ||
            presenter.State == OverlappedPresenterState.Minimized) return;

        var scale = RootGrid.XamlRoot?.RasterizationScale ?? 1;
        var size = _appWindow.Size;
        var clientSize = _appWindow.ClientSize;
        var width = (int)Math.Ceiling(MinimumClientWidth * scale) + Math.Max(0, size.Width - clientSize.Width);
        var contentHeight = Math.Max(MinimumClientHeight, AppTitleBar.ActualHeight + MainContentLayout.DesiredSize.Height);
        var height = (int)Math.Ceiling(contentHeight * scale) + Math.Max(0, size.Height - clientSize.Height);

        // Keep the window within the available desktop on smaller or scaled displays.
        // The existing vertical ScrollViewer keeps the editor accessible at shorter heights.
        var workArea = DisplayArea.GetFromWindowId(_appWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        if (workArea.Width > 0) width = Math.Min(width, workArea.Width);
        if (workArea.Height > 0) height = Math.Min(height, workArea.Height);

        if (presenter.PreferredMinimumWidth != width) presenter.PreferredMinimumWidth = width;
        if (presenter.PreferredMinimumHeight != height) presenter.PreferredMinimumHeight = height;

        if (presenter.State == OverlappedPresenterState.Restored && (size.Width < width || size.Height < height))
        {
            var nextWidth = Math.Max(size.Width, width);
            var nextHeight = Math.Max(size.Height, height);
            if (workArea.Width > 0 && workArea.Height > 0)
            {
                var position = _appWindow.Position;
                var x = Math.Clamp(position.X, workArea.X, Math.Max(workArea.X, workArea.X + workArea.Width - nextWidth));
                var y = Math.Clamp(position.Y, workArea.Y, Math.Max(workArea.Y, workArea.Y + workArea.Height - nextHeight));
                _appWindow.MoveAndResize(new RectInt32(x, y, nextWidth, nextHeight));
            }
            else _appWindow.Resize(new SizeInt32(nextWidth, nextHeight));
        }
    }
}
