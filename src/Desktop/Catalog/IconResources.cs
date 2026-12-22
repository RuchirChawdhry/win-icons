// Adapted from IconExtractor, Copyright (C) 2014 Tsuda Kageyu.
// BSD 2-Clause. Full conditions and disclaimer in licenses/IconExtractor.txt.
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using WinIcons.Core;

namespace WinIcons.Catalog;

internal static class IconResources
{
    private const int ImageType = 3, GroupType = 14;
    private const int MaxBytes = 64 * 1024 * 1024;
    private const uint AsDataFile = 2, AsImageResource = 32, LocalOnly = 1;

    public static Mark[] Scan(string file)
    {
        if (Path.GetExtension(file).Equals(".ico", StringComparison.OrdinalIgnoreCase))
            return [new("ICO", Path.GetFileNameWithoutExtension(file))];

        using var module = Open(file);
        List<Mark> marks = [];
        // Copy string names in the callback. Their addresses expire on return.
        bool ok = EnumResourceNamesExW(module, GroupType, (_, _, name, _) =>
        {
            if ((nuint)name <= ushort.MaxValue)
                marks.Add(new($"#{name}", $"Icon {name}", ResourceId: (int)name));
            else if (Marshal.PtrToStringUni(name) is { } text)
                marks.Add(new("@" + text, text, ResourceName: text));
            return true;
        }, 0, LocalOnly, 0);
        int error = Marshal.GetLastWin32Error();
        if (!ok && error is not (0 or 1812 or 1813 or 1814 or 1815)) throw new Win32Exception(error);
        return marks.ToArray();
    }

    public static byte[] Read(Hit hit)
    {
        if (hit.Mark.Code == "ICO")
        {
            using var file = File.OpenRead(hit.Source.Location);
            if (file.Length > MaxBytes) throw new InvalidDataException("Icon exceeds 64 MiB.");
            byte[] bytes = new byte[file.Length];
            file.ReadExactly(bytes);
            return bytes;
        }

        using var module = Open(hit.Source.Location);
        nint name = hit.Mark.ResourceName is string text ? Marshal.StringToHGlobalUni(text) : hit.Mark.ResourceId!.Value;
        byte[] directory;
        try { directory = Resource(module, name, GroupType); }
        finally { if (hit.Mark.ResourceName != null) Marshal.FreeHGlobal(name); }

        if (directory.Length < 6 || BitConverter.ToUInt32(directory) != 0x10000)
            throw new InvalidDataException("Invalid icon group.");
        int count = BitConverter.ToUInt16(directory, 4);
        if (count == 0 || count > 1024 || 6 + count * 14 > directory.Length)
            throw new InvalidDataException("Invalid frame directory.");

        using var stream = new MemoryStream();
        using var output = new BinaryWriter(stream);
        output.Write(directory, 0, 6);
        int offset = 6 + 16 * count;
        for (int i = 0; i < count; i++)
        {
            int entry = 6 + i * 14;
            var picture = Resource(module, BitConverter.ToUInt16(directory, entry + 12), ImageType);
            if (picture.Length > MaxBytes - offset) throw new InvalidDataException("Icon exceeds 64 MiB.");
            output.Seek(6 + 16 * i, SeekOrigin.Begin);
            output.Write(directory, entry, 8);
            output.Write(picture.Length);
            output.Write(offset);
            output.Seek(offset, SeekOrigin.Begin);
            output.Write(picture);
            offset += picture.Length;
        }
        return stream.ToArray();
    }

    private static Module Open(string file)
    {
        var module = LoadLibraryExW(Path.GetFullPath(file), 0, AsDataFile | AsImageResource);
        if (module.IsInvalid) throw new Win32Exception();
        return module;
    }

    private static byte[] Resource(Module module, nint name, nint type)
    {
        var info = FindResourceW(module, name, type);
        if (info == 0) throw new Win32Exception();
        uint size = SizeofResource(module, info);
        if (size is 0 or > MaxBytes) throw new InvalidDataException("Invalid resource size.");
        var handle = LoadResource(module, info);
        if (handle == 0) throw new Win32Exception();
        var data = LockResource(handle);
        if (data == 0) throw new Win32Exception();
        var bytes = new byte[size];
        Marshal.Copy(data, bytes, 0, bytes.Length);
        GC.KeepAlive(module);
        return bytes;
    }

    private sealed class Module : SafeHandleZeroOrMinusOneIsInvalid
    {
        public Module() : base(true) { }
        protected override bool ReleaseHandle() => FreeLibrary(handle);
    }

    private delegate bool Visit(nint module, nint type, nint name, nint state);
    [DllImport("kernel32", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern Module LoadLibraryExW(string path, nint reserved, uint flags);
    [DllImport("kernel32", SetLastError = true)]
    private static extern bool FreeLibrary(nint module);
    [DllImport("kernel32", ExactSpelling = true, SetLastError = true)]
    private static extern bool EnumResourceNamesExW(Module module, nint type, Visit visit, nint state, uint flags, ushort language);
    [DllImport("kernel32", ExactSpelling = true, SetLastError = true)]
    private static extern nint FindResourceW(Module module, nint name, nint type);
    [DllImport("kernel32", SetLastError = true)]
    private static extern nint LoadResource(Module module, nint info);
    [DllImport("kernel32", SetLastError = true)]
    private static extern nint LockResource(nint data);
    [DllImport("kernel32", SetLastError = true)]
    private static extern uint SizeofResource(Module module, nint info);
}
