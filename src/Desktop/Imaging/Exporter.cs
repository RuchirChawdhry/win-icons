using System.Text.Json;
using WinIcons.Catalog;
using WinIcons.Core;

namespace WinIcons.Imaging;

internal static class Exporter
{
    public static async Task Save(string path, string extension, Hit? hit, Results results, int size,
        bool whiteInk, CancellationToken token)
    {
        var temp = Path.Combine(Path.GetDirectoryName(path)!, $".{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
            {
                if (extension == "json")
                {
                    // Stream every filtered hit, including pages that have never been displayed.
                    var rows = results.Read().Select(h => new
                    {
                        kind = h.Source.Kind.ToString(), source = h.Source.Location,
                        face = h.Source.Face, code = h.Mark.Code, name = h.Mark.Name,
                        character = h.Mark.Character, tags = h.Mark.Tags
                    });
                    await JsonSerializer.SerializeAsync(file, rows, cancellationToken: token);
                }
                else if (hit != null)
                {
                    var bytes = extension switch
                    {
                        "ico" when !hit.Source.IsFont => IconResources.Read(hit),
                        "ico" => await GlyphIcon(hit, whiteInk, token),
                        "png" or "jpg" => await Renderer.Raster(hit, size, extension == "jpg", whiteInk),
                        _ => throw new ArgumentException("Unsupported format.")
                    };
                    await file.WriteAsync(bytes, token);
                }
                else throw new InvalidOperationException("Select an icon first.");
            }
            token.ThrowIfCancellationRequested();
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }

    private static async Task<byte[]> GlyphIcon(Hit hit, bool whiteInk, CancellationToken token)
    {
        List<(int, byte[])> frames = [];
        foreach (int size in new[] { 16, 20, 24, 32, 48, 64, 128, 256 })
        {
            token.ThrowIfCancellationRequested();
            frames.Add((size, await Renderer.Raster(hit, size, whiteInk: whiteInk)));
        }
        return IconFile.Pack(frames);
    }
}
