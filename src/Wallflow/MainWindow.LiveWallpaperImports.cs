using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using WinRT.Interop;
using Forms = System.Windows.Forms;

namespace Wallflow;

public sealed partial class MainWindow
{
    private bool _importingLiveWallpapers;
    private bool _wallpaperGalleryOpen;

    private async void LiveWallpaperGallery_Click(object sender, RoutedEventArgs args)
    {
        if (_liveCatalog is null || _selected is null || !ApplyButton.IsEnabled || _wallpaperGalleryOpen) return;
        _wallpaperGalleryOpen = true;
        try
        {
            while (!_exitRequested && _selected is not null)
            {
                var current = (LiveWallpaperBox.SelectedItem as LiveWallpaperPreset)?.Id;
                var chosen = await LiveWallpaperGallery.ShowAsync(RootGrid.XamlRoot, MonitorDisplayName(_selected),
                    _liveCatalog.All, current, LivePreview, _liveCatalog.Library.HasRemoved);
                if (chosen is null || _exitRequested) return;
                switch (chosen.Action)
                {
                    case LiveWallpaperGalleryAction.Select when chosen.Wallpaper is { } wallpaper:
                        SelectLiveWallpaper(wallpaper);
                        return;
                    case LiveWallpaperGalleryAction.Customize when chosen.Wallpaper is { } customizable:
                        SelectLiveWallpaper(customizable);
                        _ = OpenLiveCustomizationAsync();
                        return;
                    case LiveWallpaperGalleryAction.ShowFiles when chosen.Wallpaper is { } files:
                        await Windows.System.Launcher.LaunchFolderPathAsync(_liveCatalog.PathFor(files));
                        break;
                    case LiveWallpaperGalleryAction.Remove when chosen.Wallpaper is { } removed:
                        await RemoveWallpaperFromLibraryAsync(removed);
                        break;
                    case LiveWallpaperGalleryAction.Restore:
                        try { _liveCatalog.RestoreRemoved(); }
                        finally { RefreshWallpaperLibraryView(); }
                        break;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or COMException or InvalidOperationException)
        {
            PaneDiagnostics.Failure("Managing the wallpaper library", exception);
            ReportLiveImport("Pane couldn't finish changing the wallpaper library. " + exception.Message, success: false);
        }
        finally { _wallpaperGalleryOpen = false; }
    }

    private async void BrowseLiveWallpaperFiles_Click(object sender, RoutedEventArgs args)
    {
        await Task.Yield();
        if (_exitRequested || _importingLiveWallpapers) return;
        string[] paths;
        using (var picker = new Forms.OpenFileDialog
        {
            Title = "Add live wallpapers",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Filter = "Live wallpapers|" + string.Join(";", LiveWallpaperImports.FileExtensions.Select(extension => "*" + extension)),
            Multiselect = true,
            CheckFileExists = true,
            RestoreDirectory = true
        })
        {
            if (!TryShowImportPicker(picker)) return;
            paths = picker.FileNames;
        }
        if (paths.Length > 0) await ImportLiveWallpapersAsync(paths);
    }

    private async void BrowseLiveWallpaperFolder_Click(object sender, RoutedEventArgs args)
    {
        await Task.Yield();
        if (_exitRequested || _importingLiveWallpapers) return;
        string path;
        using (var picker = new Forms.FolderBrowserDialog
        {
            Description = "Choose the folder that contains the live wallpaper",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        })
        {
            if (!TryShowImportPicker(picker)) return;
            path = picker.SelectedPath;
        }
        if (!string.IsNullOrEmpty(path)) await ImportLiveWallpapersAsync([path]);
    }

    private bool TryShowImportPicker(Forms.CommonDialog picker)
    {
        try
        {
            var owner = new PickerOwner(WindowNative.GetWindowHandle(this));
            return picker.ShowDialog(owner) == Forms.DialogResult.OK;
        }
        catch (Exception exception) when (exception is COMException or Win32Exception or InvalidOperationException)
        {
            ReportLiveImport($"Pane couldn't open the file dialog (0x{exception.HResult:X8}). You can drop the wallpaper onto Pane.", success: false);
            return false;
        }
    }

    private sealed record PickerOwner(nint Handle) : Forms.IWin32Window;

    private async void AddLiveWallpaperLink_Click(object sender, RoutedEventArgs args)
    {
        var link = new TextBox { Header = "Wallpaper link", PlaceholderText = "https://", MinWidth = 300 };
        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = "Add a wallpaper link",
            Content = link,
            PrimaryButtonText = "Add wallpaper",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = false
        };
        link.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = LiveWallpaperImports.TryParseLink(link.Text, out _);
        dialog.Opened += (_, _) => link.Focus(FocusState.Programmatic);
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            await ImportLiveWallpapersAsync([], link.Text);
    }

    private void LiveImport_DragOver(object sender, DragEventArgs args)
    {
        if (_liveCatalog is null || _setupManager is null || _exitRequested || _importingLiveWallpapers || !ApplyButton.IsEnabled) return;
        if (!args.DataView.Contains(StandardDataFormats.StorageItems) &&
            !args.DataView.Contains(StandardDataFormats.WebLink) && !args.DataView.Contains(StandardDataFormats.Text)) return;
        args.AcceptedOperation = DataPackageOperation.Copy;
        args.DragUIOverride.Caption = "Add live wallpaper to Pane";
        args.Handled = true;
    }

    private async void LiveImport_Drop(object sender, DragEventArgs args)
    {
        if (_liveCatalog is null || _setupManager is null || _exitRequested || _importingLiveWallpapers || !ApplyButton.IsEnabled) return;
        string[] paths = [];
        string? link = null;
        var deferral = args.GetDeferral();
        try
        {
            if (args.DataView.Contains(StandardDataFormats.StorageItems))
                paths = (await args.DataView.GetStorageItemsAsync()).Select(item => item.Path).ToArray();
            else if (args.DataView.Contains(StandardDataFormats.WebLink))
                link = (await args.DataView.GetWebLinkAsync()).AbsoluteUri;
            else if (args.DataView.Contains(StandardDataFormats.Text))
                link = await args.DataView.GetTextAsync();
            args.Handled = paths.Length > 0 || link is not null;
        }
        catch (COMException)
        {
            ReportLiveImport("Pane couldn't read the dropped wallpaper.", success: false);
        }
        finally { deferral.Complete(); }

        if (paths.Length != 0 || link is not null) await ImportLiveWallpapersAsync(paths, link);
    }

    private async Task ImportLiveWallpapersAsync(IReadOnlyList<string> paths, string? link = null)
    {
        if (_liveCatalog is null || _setupManager is null || _exitRequested || _importingLiveWallpapers || !ApplyButton.IsEnabled) return;
        var catalog = _liveCatalog;
        _importingLiveWallpapers = true;
        AddLiveWallpaperButton.IsEnabled = false;
        ReportLiveImport("Adding live wallpapers…", success: true);
        try
        {
            var (added, errors) = await Task.Run(() =>
            {
                var imported = new List<LiveWallpaperPreset>();
                var failures = new List<string>();
                void Add(Func<LiveWallpaperPreset> import)
                {
                    try { imported.Add(import()); }
                    catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or JsonException
                        or ArgumentException or NotSupportedException)
                    {
                        failures.Add(exception.Message);
                    }
                }

                if (link is not null) Add(() => catalog.Imports.ImportLink(link));
                foreach (var path in paths)
                {
                    if (string.IsNullOrWhiteSpace(path)) failures.Add("Make the file available in Explorer before importing.");
                    else Add(() => catalog.Imports.ImportFileOrFolder(path));
                }
                return (imported, failures);
            });
            if (_exitRequested) return;

            foreach (var imported in added) await catalog.Imports.TryCreateMediaThumbnailAsync(imported);
            if (_exitRequested) return;
            if (added.Count > 0)
            {
                catalog.ReloadImports();
                SelectLiveWallpaper(added[0], refreshCatalog: true);
            }
            var feedback = (added.Count, errors.Count) switch
            {
                (0, > 0) => errors[0],
                (> 0, > 0) => $"Added {added.Count}. {errors.Count} couldn't be imported. {errors[0]}",
                (1, 0) when _selected is not null => $"Added {added[0].Title}. Choose Apply to play it.",
                (1, 0) => $"Added {added[0].Title}.",
                _ => $"Added {added.Count} live wallpapers."
            };
            ReportLiveImport(feedback, success: errors.Count == 0);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or COMException or Win32Exception or InvalidOperationException)
        {
            if (!_exitRequested)
                ReportLiveImport("Pane couldn't finish adding the wallpaper. " + exception.Message, success: false);
        }
        finally
        {
            _importingLiveWallpapers = false;
            if (!_exitRequested) AddLiveWallpaperButton.IsEnabled = true;
        }
    }

    private void SelectLiveWallpaper(LiveWallpaperPreset preset, bool refreshCatalog = false)
    {
        _updatingEditor = true;
        try
        {
            if (refreshCatalog) LiveWallpaperBox.ItemsSource = _liveCatalog?.All;
            if (_selected is not null) WallpaperModeBar.SelectedItem = LiveModeItem;
            LiveWallpaperBox.SelectedItem = _liveCatalog?.Find(preset.Id);
        }
        finally { _updatingEditor = false; }
        if (_selected is null) return;
        _folderScans.Cancel(_selected.Id);
        CommitEditorToProfile();
        UpdateWallpaperModePanels();
        SetPreview(LivePreview(preset.Id));
        ValidationText.Text = "";
        RenderMonitors();
    }

    private void ReportLiveImport(string message, bool success)
    {
        if (_selected is null) ShowSetupStatus(message, showUndo: false);
        else SetWallpaperFeedback(message, success);
    }
}
