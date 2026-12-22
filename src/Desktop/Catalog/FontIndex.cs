using Microsoft.Graphics.Canvas.Text;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Unicode;
using WinIcons.Core;

namespace WinIcons.Catalog;

internal static class FontIndex
{
    private sealed record Label(string Code, string Name, string[]? Tags, bool IsSegoeFluentOnly = false);

    public static Group[] Read(CancellationToken token, Action<string> skipped, Action<Group[]> first)
    {
        using var json = typeof(FontIndex).Assembly.GetManifestResourceStream("IconsData.json")!;
        var labels = JsonSerializer.Deserialize<Label[]>(json)!
            .ToDictionary(l => Convert.ToInt32(l.Code, 16));
        Dictionary<int, Mark> unicode = [];
        using var fonts = CanvasFontSet.GetSystemFontSet();
        List<(Source Source, CanvasFontFace Face)> faces = [];
        List<Group> groups = [];
        foreach (var face in fonts.Fonts)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var source = new Source(Name(face.FamilyNames), Kind.Font, Name(face.FaceNames),
                    face.Weight.Weight, (int)face.Style, (int)face.Stretch);
                faces.Add((source, face));
            }
            catch (Exception e) { skipped(e.Message); }
        }

        foreach (var (source, face) in faces.DistinctBy(f => f.Source.Id)
            .OrderBy(f => f.Source.Location == "Segoe Fluent Icons" ? 0 : f.Source.IsSymbol ? 1 : 2)
            .ThenBy(f => f.Source.Location).ThenBy(f => Math.Abs(f.Source.Weight - 400)).ThenBy(f => f.Source.Style))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                List<Mark> items = [];
                foreach (var range in face.UnicodeRanges.OrderBy(r => r.First))
                {
                    token.ThrowIfCancellationRequested();
                    for (uint scalar = range.First; scalar <= Math.Min(range.Last, 0x10FFFFu); scalar++)
                    {
                        int value = (int)scalar;
                        if (!Rune.TryCreate(value, out var rune) || Rune.IsControl(rune) || Rune.IsWhiteSpace(rune)
                            || Rune.GetUnicodeCategory(rune) == UnicodeCategory.Format) continue;

                        if (labels.TryGetValue(value, out var label) &&
                            (source.Location == "Segoe Fluent Icons" ||
                             source.Location == "Segoe MDL2 Assets" && !label.IsSegoeFluentOnly))
                            items.Add(Mark.Glyph(value, label.Name, string.Join(" ", label.Tags ?? [])));
                        else
                        {
                            if (!unicode.TryGetValue(value, out var mark))
                                unicode[value] = mark = Mark.Glyph(value, UnicodeInfo.GetName(value));
                            items.Add(mark);
                        }
                    }
                }
                if (items.Count == 0) continue;
                groups.Add(new(source, items.ToArray()));
                if (groups.Count == 1) first(groups.ToArray());
            }
            catch (Exception e) when (e is not OperationCanceledException) { skipped(source.Display + " · " + e.Message); }
        }
        return groups.ToArray();
    }

    private static string Name(IReadOnlyDictionary<string, string> names) =>
        names.TryGetValue("en-us", out var english) ? english : names.Values.First();
}
