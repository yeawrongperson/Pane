using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Wallflow;

internal static class LiveWallpaperGallery
{
    public static async Task<LiveWallpaperPreset?> ShowAsync(XamlRoot root, string display,
        IReadOnlyList<LiveWallpaperPreset> wallpapers, string? selection, Func<string, string?> previewPath)
    {
        var gallery = new GridView { SelectionMode = ListViewSelectionMode.Single };
        AutomationProperties.SetName(gallery, "Live wallpaper previews");
        ScrollViewer.SetHorizontalScrollBarVisibility(gallery, ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(gallery, ScrollBarVisibility.Auto);
        var cards = new List<(GridViewItem Item, Grid Preview)>();
        foreach (var wallpaper in wallpapers)
        {
            var card = CreateCard(wallpaper, previewPath(wallpaper.Id));
            cards.Add(card);
            gallery.Items.Add(card.Item);
            if (wallpaper.Id == selection) gallery.SelectedItem = card.Item;
        }

        var title = new StackPanel { Spacing = 4 };
        title.Children.Add(new TextBlock { Text = "Live wallpapers", FontSize = 25, FontWeight = FontWeights.SemiBold });
        title.Children.Add(new TextBlock { Text = display, FontSize = 13, Foreground = Brush("SecondaryTextBrush") });
        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = title,
            Content = gallery,
            PrimaryButtonText = "Select wallpaper",
            CloseButtonText = "Cancel",
            IsPrimaryButtonEnabled = gallery.SelectedItem is not null,
            DefaultButton = ContentDialogButton.Primary
        };
        dialog.Resources["ContentDialogMaxWidth"] = 960d;
        dialog.Resources["ContentDialogMaxHeight"] = 760d;
        gallery.SelectionChanged += (_, _) => dialog.IsPrimaryButtonEnabled = gallery.SelectedItem is not null;

        void Fit()
        {
            gallery.Width = Math.Clamp(root.Size.Width - 96, 216, 896);
            gallery.Height = Math.Clamp(root.Size.Height - 180, 145, 490);
            var available = gallery.Width - 18;
            var columns = available >= 740 ? 3 : available >= 460 ? 2 : 1;
            var width = Math.Floor(available / columns) - 12;
            foreach (var (item, preview) in cards)
            {
                item.Width = width;
                preview.Height = Math.Round((width - 12) * 9 / 16);
            }
        }

        Fit();
        Windows.Foundation.TypedEventHandler<XamlRoot, XamlRootChangedEventArgs> resize = (_, _) => Fit();
        root.Changed += resize;
        try
        {
            if (await dialog.ShowAsync() == ContentDialogResult.Primary && gallery.SelectedItem is GridViewItem { Tag: LiveWallpaperPreset wallpaper })
                return wallpaper;
            return null;
        }
        finally { root.Changed -= resize; }
    }

    private static (GridViewItem Item, Grid Preview) CreateCard(LiveWallpaperPreset wallpaper, string? path)
    {
        var (label, glyph) = wallpaper.Source switch
        {
            LiveWallpaperSource.BuiltIn => ("Built-in wallpaper", "\uE790"),
            LiveWallpaperSource.Website => (new Uri(wallpaper.Url).IdnHost, "\uE774"),
            LiveWallpaperSource.Media => (wallpaper.Link is null ? "Local media" : "Linked media", "\uE8B2"),
            _ => ("Imported wallpaper", "\uE943")
        };
        var placeholder = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Spacing = 7 };
        placeholder.Children.Add(new FontIcon { Glyph = glyph, FontSize = 24, Foreground = Brush("AccentBrush") });
        placeholder.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = Brush("SecondaryTextBrush"),
            TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 175 });
        var preview = new Grid { Background = Brush("SetupActiveCardBackgroundBrush"), CornerRadius = new(9) };
        preview.Children.Add(placeholder);
        if (File.Exists(path))
        {
            var image = new Image
            {
                Stretch = Stretch.UniformToFill,
                Source = new BitmapImage(new Uri(path!)) { DecodePixelWidth = 640 }
            };
            image.ImageOpened += (_, _) => placeholder.Visibility = Visibility.Collapsed;
            preview.Children.Add(image);
        }

        var content = new StackPanel { Spacing = 6 };
        content.Children.Add(preview);
        content.Children.Add(new TextBlock { Text = wallpaper.Title, FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis });
        content.Children.Add(new TextBlock { Text = wallpaper.Description, TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 2, Height = 34, FontSize = 12, Foreground = Brush("SecondaryTextBrush") });
        var item = new GridViewItem { Tag = wallpaper, Content = content, Padding = new(6), Margin = new(0, 0, 12, 12),
            HorizontalContentAlignment = HorizontalAlignment.Stretch, CornerRadius = new(12) };
        AutomationProperties.SetName(item, wallpaper.Title);
        AutomationProperties.SetHelpText(item, wallpaper.Description);
        ToolTipService.SetToolTip(item, wallpaper.Title + Environment.NewLine + wallpaper.Description);
        return (item, preview);
    }

    private static Brush Brush(string name) => (Brush)Application.Current.Resources[name];
}
