using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI.Text;
using WinIcons.Core;
using WinIcons.Imaging;

namespace WinIcons;

public sealed partial class MainWindow
{
    private readonly SemaphoreSlim decoders = new(3);
    private readonly Dictionary<string, BitmapImage> thumbnails = [];
    private readonly Queue<string> insertionOrder = [];

    private void TileLoaded(object sender, RoutedEventArgs args)
    {
        if (sender is ContentControl { DataContext: Hit item } host) ShowImage(host, item, false);
    }

    private void TileChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        if (sender is ContentControl { IsLoaded: true } host && args.NewValue is Hit item)
            ShowImage(host, item, false);
    }

    private void TileUnloaded(object sender, RoutedEventArgs args)
    {
        if (sender is ContentControl host) { host.Tag = null; host.Content = null; }
    }

    private async void ShowImage(ContentControl host, Hit hit, bool large)
    {
        host.Tag = hit;
        host.Content = null;
        int size = large ? 144 : 38;
        bool Current() => ReferenceEquals(host.Tag, hit) && !lifetime.IsCancellationRequested;
        try
        {
            var source = hit.Source;
            if (source.IsFont)
            {
                host.Content = new TextBlock
                {
                    FontFamily = new FontFamily(source.Location), Text = hit.Mark.Character,
                    FontWeight = new FontWeight { Weight = source.Weight }, FontSize = size,
                    FontStretch = (FontStretch)source.Stretch, FontStyle = (FontStyle)source.Style,
                    IsColorFontEnabled = true, TextAlignment = TextAlignment.Center
                };
                return;
            }

            var key = hit.Key + (large ? "|large" : "|tile");
            if (!thumbnails.TryGetValue(key, out var image))
            {
                await decoders.WaitAsync(lifetime.Token);
                try
                {
                    if (!Current()) return;
                    int pixels = large ? 256 : 80;
                    var data = await Task.Run(() => Renderer.Raster(hit, pixels), lifetime.Token);
                    if (!Current()) return;
                    using var input = new MemoryStream(data);
                    using var stream = input.AsRandomAccessStream();
                    image = new BitmapImage();
                    await image.SetSourceAsync(stream);
                    if (!Current()) return;
                    if (thumbnails.TryAdd(key, image))
                    {
                        insertionOrder.Enqueue(key);
                        if (insertionOrder.Count > 128) thumbnails.Remove(insertionOrder.Dequeue());
                    }
                }
                finally { decoders.Release(); }
            }
            host.Content = new Image { Source = image, Width = size, Height = size };
        }
        catch (Exception e)
        {
            if (!Current()) return;
            var unavailable = new FontIcon { Glyph = "\uE783", FontSize = 24 };
            ToolTipService.SetToolTip(unavailable, e.Message);
            host.Content = unavailable;
        }
    }

    private void UpdateSelection()
    {
        var item = Selected;
        bool saved = item != null && favorites.Contains(item.Key);
        CopyButton.IsEnabled = StarButton.IsEnabled = CodeButton.IsEnabled = item != null;
        StarButton.Icon = new FontIcon { Glyph = saved ? "\uE735" : "\uE734" };
        StarButton.Label = saved ? "Unfavorite" : "Favorite";
        NameText.Text = item?.Mark.Name ?? "Select an icon";
        CodeButton.Content = item?.Mark.Code ?? "—";
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(CodeButton,
            item == null ? "Copy code" : $"Copy code {item.Mark.Code}");
        TagText.Text = item?.Mark.Tags ?? "";
        TagText.Visibility = TagText.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        LocationText.Text = item == null ? "" : item.Source.IsFont ? item.Source.Display : item.Source.Location;
        if (item == null) { Preview.Tag = null; Preview.Content = null; }
        else ShowImage(Preview, item, true);
    }
}
