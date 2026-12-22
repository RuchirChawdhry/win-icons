using System.Globalization;
using WinIcons.Core;

namespace WinIcons.Catalog;

internal sealed record Snapshot(Group[] Groups, int Checked, int Reused, int Skipped, string? LastError);

internal static class Indexer
{
    private sealed record FileEntry(long Size, long Modified, Mark[] Items);
    private const string Cache = "modules-v1.json";

    public static Snapshot Scan(string[] folders, bool refresh, IProgress<Snapshot> progress, CancellationToken token)
    {
        int skipped = 0, checkedFiles = 0, reused = 0;
        string? lastError = null;
        void Skip(string message) { skipped++; lastError = message; }
        Snapshot Current(Group[] data) => new(data, checkedFiles, reused, skipped, lastError);
        List<Group> groups = [];
        try
        {
            groups.AddRange(FontIndex.Read(token, Skip, first => progress.Report(Current(first))));
        }
        catch (Exception e) when (e is not OperationCanceledException) { Skip("Fonts · " + e.Message); }
        progress.Report(Current(groups.ToArray()));

        Dictionary<string, FileEntry> cache = refresh ? [] : LocalData.Load<Dictionary<string, FileEntry>>(Cache);
        Dictionary<string, FileEntry> next = new(StringComparer.OrdinalIgnoreCase);
        long lastUpdate = Environment.TickCount64;
        foreach (var (folder, recursive) in Roots(folders))
        {
            token.ThrowIfCancellationRequested();
            var options = new EnumerationOptions
            {
                IgnoreInaccessible = true, RecurseSubdirectories = recursive,
                AttributesToSkip = FileAttributes.ReparsePoint
            };
            try
            {
                foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", options))
                {
                    token.ThrowIfCancellationRequested();
                    Kind? type = file.Extension.ToLowerInvariant() switch
                    {
                        ".dll" or ".exe" or ".mun" or ".ocx" => Kind.Module,
                        ".mui" => Kind.Language,
                        ".ico" or ".icl" or ".cpl" or ".scr" => Kind.Legacy,
                        _ => null
                    };
                    if (type == null || next.ContainsKey(file.FullName)) continue;
                    checkedFiles++;
                    try
                    {
                        var path = file.FullName;
                        long modified = file.LastWriteTimeUtc.Ticks;
                        if (cache.TryGetValue(path, out var entry) && entry is { Items: not null }
                            && entry.Size == file.Length && entry.Modified == modified) reused++;
                        else entry = new(file.Length, modified, IconResources.Scan(path));
                        next[path] = entry;
                        if (entry.Items.Length > 0) groups.Add(new(new(path, type.Value), entry.Items));
                    }
                    catch (Exception e) when (e is not OperationCanceledException) { Skip(file.Name + " · " + e.Message); }

                    if (Environment.TickCount64 - lastUpdate > 750)
                    {
                        progress.Report(Current(groups.ToArray()));
                        lastUpdate = Environment.TickCount64;
                    }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Skip(e.Message); }
        }
        token.ThrowIfCancellationRequested();
        try { LocalData.Save(Cache, next); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Skip("Cache · " + e.Message); }
        return Current(groups.ToArray());
    }

    private static IEnumerable<(string Path, bool Recursive)> Roots(string[] extras)
    {
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        yield return (Path.Combine(windows, "SystemResources"), true);
        yield return (windows, false);
        var languages = CultureInfo.GetCultures(CultureTypes.AllCultures)
            .Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (string root in new[] { windows, Environment.SystemDirectory, Path.Combine(windows, "SysWOW64") })
        {
            if (!Directory.Exists(root)) continue;
            if (root != windows) yield return (root, false);
            // Enumerate actual folders instead of probing a path per possible culture.
            var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (var dir in new DirectoryInfo(root).EnumerateDirectories("*", options))
                if (languages.Contains(dir.Name)) yield return (dir.FullName, false);
        }
        foreach (var name in new[] { "Resources", "SystemApps" })
        {
            var folder = Path.Combine(windows, name);
            if (Directory.Exists(folder)) yield return (folder, true);
        }
        foreach (var path in extras) yield return (path, true);
    }
}
