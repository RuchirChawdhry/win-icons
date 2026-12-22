using System.Text.Json;

namespace WinIcons.Catalog;

internal sealed class Preferences
{
    public bool Light { get; set; }
    public bool WhiteInk { get; set; }
    public bool Wide { get; set; } = true;
    public int Size { get; set; } = 256;
    public string[] Favorites { get; set; } = [];
    public string[] Folders { get; set; } = [];
}

internal static class LocalData
{
    private static string FileFor(string name) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinIcons", name);

    public static T Load<T>(string name) where T : class, new()
    {
        try
        {
            using var stream = File.OpenRead(FileFor(name));
            return JsonSerializer.Deserialize<T>(stream) ?? new T();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { return new(); }
    }

    public static void Save<T>(string name, T data)
    {
        var path = FileFor(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            using (var stream = File.Create(temp)) JsonSerializer.Serialize(stream, data);
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}
