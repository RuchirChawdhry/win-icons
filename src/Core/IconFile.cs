namespace WinIcons.Core;

public static class IconFile
{
    // Windows accepts PNG payloads in ICO entries. A zero dimension means 256 px.
    public static byte[] Pack(IReadOnlyList<(int Size, byte[] Png)> frames)
    {
        if (frames.Count is < 1 or > 256) throw new ArgumentOutOfRangeException(nameof(frames));
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)frames.Count);
        int offset = 6 + frames.Count * 16;
        foreach (var (size, bytes) in frames)
        {
            if (size is < 1 or > 256 || bytes.Length == 0) throw new InvalidDataException("Invalid ICO frame.");
            writer.Write((byte)(size % 256));
            writer.Write((byte)(size % 256));
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write(bytes.Length);
            writer.Write(offset);
            offset = checked(offset + bytes.Length);
        }
        foreach (var frame in frames) writer.Write(frame.Png);
        return buffer.ToArray();
    }
}
