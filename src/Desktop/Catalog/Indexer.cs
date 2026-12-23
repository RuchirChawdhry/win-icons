using System.Globalization;
using WinIcons.Core;

namespace WinIcons.Catalog;

internal sealed record Snapshot(Group[] Groups, int Checked, int Skipped, string? LastError, bool FromDisk = false);

internal static class Indexer
{
    public static Snapshot Open(string[] folders, bool refresh, IProgress<Snapshot> progress, CancellationToken token)
    {
        if (!refresh && LocalData.LoadCatalog(token) is { } saved) return saved;

        // A second Jump List activation during first launch must reuse the first scan.
        using var writer = new Mutex(false, @"Local\RuchirChawdhry.WinIcons.Index");
        try
        {
            while (!writer.WaitOne(250)) token.ThrowIfCancellationRequested();
        }
        catch (AbandonedMutexException) { /* A previous writer exited. SQLite rolls back its transaction. */ }
        try
        {
            token.ThrowIfCancellationRequested();
            if (!refresh && LocalData.LoadCatalog(token) is { } completed) return completed;
            var result = Scan(folders, progress, token);
            if (result.Groups.Length == 0 && result.Skipped > 0)
                throw new InvalidDataException(result.LastError ?? "No sources could be read.");
            LocalData.ReplaceCatalog(result, token);
            return result;
        }
        finally { writer.ReleaseMutex(); }
    }

    private static Snapshot Scan(string[] folders, IProgress<Snapshot> progress, CancellationToken token)
    {
        int skipped = 0, checkedFiles = 0;
        string? lastError = null;
        void Skip(string message) { skipped++; lastError = message; }
        Snapshot Current(Group[] data) => new(data, checkedFiles, skipped, lastError);
        List<Group> groups = [];
        try
        {
            groups.AddRange(FontIndex.Read(token, Skip, first => progress.Report(Current(first))));
        }
        catch (Exception e) when (e is not OperationCanceledException) { Skip("Fonts · " + e.Message); }
        progress.Report(Current(groups.ToArray()));

        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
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
                    if (type == null || !seen.Add(file.FullName)) continue;
                    checkedFiles++;
                    try
                    {
                        var path = file.FullName;
                        var items = IconResources.Scan(path);
                        if (items.Length > 0) groups.Add(new(new(path, type.Value), items));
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
