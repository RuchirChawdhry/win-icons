using System.Globalization;
using System.Text;

namespace WinIcons.Core;

public enum CuratedFilter { All, EssentialUI, Classic }

public static class IconCollections
{
    public static bool IsSymbol(int scalar) =>
        Rune.TryCreate(scalar, out var rune) && Rune.GetUnicodeCategory(rune) is
            UnicodeCategory.MathSymbol or UnicodeCategory.CurrencySymbol or
            UnicodeCategory.ModifierSymbol or UnicodeCategory.OtherSymbol or UnicodeCategory.PrivateUse;

    // Segoe Fluent Icons. Keep this selection independent of search labels and locale.
    private static readonly HashSet<int> Essential =
    [
        0xE700, 0xE701, 0xE702, 0xE70F, 0xE710, 0xE711, 0xE712, 0xE713,
        0xE715, 0xE716, 0xE717, 0xE718, 0xE71A, 0xE71B, 0xE71C, 0xE71F,
        0xE721, 0xE722, 0xE723, 0xE724, 0xE72A, 0xE72B, 0xE72C, 0xE72D,
        0xE72E, 0xE734, 0xE735, 0xE738, 0xE73E, 0xE749, 0xE74A, 0xE74B,
        0xE74D, 0xE74E, 0xE74F, 0xE767, 0xE768, 0xE769, 0xE76B, 0xE76C,
        0xE774, 0xE77A, 0xE77B, 0xE77F, 0xE783, 0xE785, 0xE787, 0xE78B,
        0xE792, 0xE7A6, 0xE7A7, 0xE7BA, 0xE80F, 0xE890, 0xE895, 0xE896,
        0xE897, 0xE898, 0xE8A3, 0xE8A5, 0xE8B7, 0xE8C6, 0xE8C8, 0xE8CB,
        0xE8E5, 0xE8FB, 0xE91B, 0xE946
    ];

    // RT_GROUP_ICON identifiers, never positions in the Change Icon dialog.
    private static readonly Dictionary<string, HashSet<int>> Classic = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pifmgr.dll"] = [1, 2, 3, 4, 5, 6, 8, 9, 10, 12, 14, 16, 18, 20, 22, 24, 26, 28, 30, 32, 34, 36],
        ["moricons.dll"] = [1, 2, 3, 4, 5, 6, 7, 8, 10, 12, 15, 18, 21, 24, 27, 30, 33, 36, 40, 48],
        ["shell32.dll"] = [1, 2, 3, 4, 5, 6, 8, 9, 12, 13, 15, 16, 17, 18, 22, 23, 28, 32, 33, 34, 35, 303]
    };

    private static readonly HashSet<string> Vintage = new(StringComparer.OrdinalIgnoreCase)
    {
        "pifmgr.dll", "moricons.dll", "progman.exe", "progman.dll", "winfile.exe",
        "winfile.dll", "msdos.exe", "msdos.dll", "cool.dll", "modemui.dll", "w95inf32.dll"
    };

    private static string Module(Source source)
    {
        var file = source.Display;
        return file.EndsWith(".mun", StringComparison.OrdinalIgnoreCase) ||
               file.EndsWith(".mui", StringComparison.OrdinalIgnoreCase) ? file[..^4] : file;
    }

    public static Group[] SelectGroups(Group[] catalog, Scope scope, CuratedFilter filter)
    {
        if (scope == Scope.Nostalgia)
            return catalog.Where(g => !g.Source.IsFont && Vintage.Contains(Module(g.Source))).ToArray();
        if (scope != Scope.Curated) return catalog;

        List<Group> selected = [];
        HashSet<(string, int)> seen = [];
        foreach (var group in catalog)
        {
            var source = group.Source;
            string family = source.IsFont ? source.Location : Module(source);
            HashSet<int> ids;
            if (source.IsFont)
            {
                if (filter == CuratedFilter.Classic || family != "Segoe Fluent Icons") continue;
                ids = Essential;
            }
            else
            {
                if (filter == CuratedFilter.EssentialUI || !Classic.TryGetValue(family, out var classic)) continue;
                ids = classic;
            }

            var key = family.ToUpperInvariant();
            var items = group.Items.Where(m =>
            {
                int id = source.IsFont ? m.Scalar : m.ResourceId ?? -1;
                return ids.Contains(id) && seen.Add((key, id));
            }).ToArray();
            if (items.Length > 0) selected.Add(new(source, items));
        }
        return selected.ToArray();
    }
}
