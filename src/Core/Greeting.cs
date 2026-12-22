namespace WinIcons.Core;

public static class Greeting
{
    public static string For(string name) =>
        string.IsNullOrWhiteSpace(name) ? "Hello!" : $"Hello, {name.Trim()}!";
}
