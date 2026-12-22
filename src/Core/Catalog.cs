using System.Text;

namespace WinIcons.Core;

public enum Kind { Font, Module, Language, Legacy }
public enum Scope { All, Symbols, Fonts, Modules, Languages, Legacy, Favorites }

public sealed record Source(string Location, Kind Kind, string Face = "", ushort Weight = 400,
    int Style = 0, int Stretch = 5)
{
    public bool IsFont => Kind == Kind.Font;
    public bool IsSymbol => IsFont && Location is "Segoe Fluent Icons" or "Segoe MDL2 Assets"
        or "Segoe UI Symbol" or "Segoe UI Emoji" or "Webdings" or "Wingdings" or "Wingdings 2" or "Wingdings 3";
    public string Display { get; } = Kind == Kind.Font ? $"{Location} {Face}".Trim() : Path.GetFileName(Location);
    public string Id { get; } = Kind == Kind.Font
        ? $"font|{Location}|{Weight}|{Style}|{Stretch}|{Face}" : $"file|{Location}";

    public bool Includes(Scope scope) => scope switch
    {
        Scope.Fonts => IsFont,
        Scope.Symbols => IsSymbol,
        Scope.Modules => Kind == Kind.Module,
        Scope.Languages => Kind == Kind.Language,
        Scope.Legacy => Kind == Kind.Legacy,
        _ => true
    };
}

// Share character metadata between faces. Avoid a view model per glyph in the catalog.
public sealed record Mark(string Code, string Name, string Character = "", string Tags = "",
    int? ResourceId = null, string? ResourceName = null)
{
    public static Mark Glyph(int scalar, string? name, string tags = "") =>
        new($"U+{scalar:X4}", name ?? $"U+{scalar:X4}", new Rune(scalar).ToString(), tags);

    public bool Matches(string term)
    {
        if (term.StartsWith("U+", StringComparison.OrdinalIgnoreCase) || term.StartsWith('#'))
            return Code.Equals(term, StringComparison.OrdinalIgnoreCase);
        return Code.Contains(term, StringComparison.OrdinalIgnoreCase)
            || Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || Tags.Contains(term, StringComparison.OrdinalIgnoreCase) || Character == term;
    }
}

public sealed record Hit(Source Source, Mark Mark)
{
    public string Key => KeyOf(Source, Mark);
    public static string KeyOf(Source source, Mark mark) => $"{source.Id}|{mark.Code}";
    public string Reference => Source.IsFont ? $"{Source.Display} · {Mark.Code}" : $"{Source.Location} · {Mark.Code}";
}

public sealed record Group(Source Source, Mark[] Items);

public sealed record Results(Group[] Groups)
{
    public int Count { get; } = Groups.Sum(g => g.Items.Length);
    public IEnumerable<Hit> Read(int skip = 0)
    {
        foreach (var group in Groups)
        {
            if (skip >= group.Items.Length)
            {
                skip -= group.Items.Length;
                continue;
            }
            for (int i = skip; i < group.Items.Length; ++i)
                yield return new(group.Source, group.Items[i]);
            skip = 0;
        }
    }

    public static Results Find(IEnumerable<Group> catalog, Scope scope, string? sourceId, string query,
        IReadOnlySet<string> favorites, CancellationToken token = default)
    {
        string[] terms = query.Split(' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        List<Group> groups = [];
        foreach (var group in catalog)
        {
            token.ThrowIfCancellationRequested();
            var source = group.Source;
            if (!source.Includes(scope) || sourceId != null && source.Id != sourceId) continue;
            if (scope == Scope.Favorites && !favorites.Any(f => f.StartsWith(source.Id + "|", StringComparison.Ordinal)))
                continue;

            var remaining = terms.Where(t => t.StartsWith('#') || t.StartsWith("U+", StringComparison.OrdinalIgnoreCase)
                || !(source.Display.Contains(t, StringComparison.OrdinalIgnoreCase)
                    || !source.IsFont && source.Location.Contains(t, StringComparison.OrdinalIgnoreCase))).ToArray();
            if (remaining.Length == 0 && scope != Scope.Favorites)
            {
                groups.Add(group);
                continue;
            }

            List<Mark> matches = [];
            for (int i = 0; i < group.Items.Length; ++i)
            {
                if ((i & 1023) == 0) token.ThrowIfCancellationRequested();
                var item = group.Items[i];
                if (MatchesAll(item, remaining) &&
                    (scope != Scope.Favorites || favorites.Contains(Hit.KeyOf(source, item))))
                    matches.Add(item);
            }
            if (matches.Count != 0) groups.Add(new(source, matches.ToArray()));
        }
        return new(groups.ToArray());
    }

    private static bool MatchesAll(Mark item, string[] terms)
    {
        foreach (var term in terms)
            if (!item.Matches(term)) return false;
        return true;
    }
}
