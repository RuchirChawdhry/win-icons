using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.UI;
using System.Numerics;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.UI.Text;
using WinIcons.Catalog;
using WinIcons.Core;

namespace WinIcons.Imaging;

internal static class Renderer
{
    public static async Task<byte[]> Raster(Hit hit, int size, bool jpeg = false, bool whiteInk = false)
    {
        var device = CanvasDevice.GetSharedDevice();
        using var target = new CanvasRenderTarget(device, size, size, 96);
        using var bitmap = hit.Source.IsFont ? null : await ReadFrame(device, IconResources.Read(hit), size);
        using (var draw = target.CreateDrawingSession())
        {
            draw.Clear(jpeg ? Colors.White : Colors.Transparent);
            if (bitmap != null)
            {
                var scale = size / Math.Max(bitmap.Size.Width, bitmap.Size.Height);
                var w = bitmap.Size.Width * scale;
                var h = bitmap.Size.Height * scale;
                draw.DrawImage(bitmap, new Rect((size - w) / 2, (size - h) / 2, w, h));
            }
            else
            {
                using var format = new CanvasTextFormat
                {
                    FontFamily = hit.Source.Location, FontSize = size,
                    FontWeight = new FontWeight { Weight = hit.Source.Weight },
                    FontStyle = (FontStyle)hit.Source.Style, FontStretch = (FontStretch)hit.Source.Stretch,
                    WordWrapping = CanvasWordWrapping.NoWrap, Options = CanvasDrawTextOptions.EnableColorFont
                };
                using var layout = new CanvasTextLayout(device, hit.Mark.Character, format, size * 2, size * 2);
                var box = layout.DrawBounds;
                if (box.Width <= 0 || box.Height <= 0) throw new InvalidDataException("This character has no visible bounds.");
                var scale = (float)(size * .86 / Math.Max(box.Width, box.Height));
                draw.Transform = Matrix3x2.CreateTranslation(-(float)(box.X + box.Width / 2), -(float)(box.Y + box.Height / 2))
                    * Matrix3x2.CreateScale(scale) * Matrix3x2.CreateTranslation(size / 2f, size / 2f);
                draw.DrawTextLayout(layout, Vector2.Zero, whiteInk && !jpeg ? Colors.White : Colors.Black);
            }
        }

        using var bytes = new MemoryStream();
        using var stream = bytes.AsRandomAccessStream();
        await target.SaveAsync(stream, jpeg ? CanvasBitmapFileFormat.Jpeg : CanvasBitmapFileFormat.Png);
        return bytes.ToArray();
    }

    private static async Task<CanvasBitmap> ReadFrame(CanvasDevice device, byte[] icon, int size)
    {
        using var input = new MemoryStream(icon);
        using var stream = input.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(BitmapDecoder.IcoDecoderId, stream);
        if (decoder.FrameCount > 1024) throw new InvalidDataException("Too many frames.");
        BitmapFrame? best = null;
        double score = double.MaxValue;
        for (uint i = 0; i < decoder.FrameCount; i++)
        {
            var frame = await decoder.GetFrameAsync(i);
            double width = Math.Max(frame.PixelWidth, frame.PixelHeight);
            if (width > 4096 || width == 0) continue;
            double penalty = width >= size ? width - size : 4096 + size - width;
            if (penalty >= score) continue;
            best = frame;
            score = penalty;
            if (score == 0) break;
        }
        if (best == null) throw new InvalidDataException("No usable image frame.");
        using var pixels = await best.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        return CanvasBitmap.CreateFromSoftwareBitmap(device, pixels);
    }
}
