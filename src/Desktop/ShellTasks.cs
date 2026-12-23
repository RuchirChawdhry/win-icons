using Microsoft.UI;
using Microsoft.UI.Xaml;
using System.Runtime.InteropServices;

namespace WinIcons;

// This is an unpackaged desktop application. Use the Shell task list and the
// same explicit AppUserModelID that the MSI assigns to both shortcuts.
internal static class ShellTasks
{
    private const string AppId = "RuchirChawdhry.WinIcons";
    private static readonly string Shell = Path.Combine(Environment.SystemDirectory, "shell32.dll");
    private const int IconIndex = -303; // Negative means resource ID, not ordinal.

    public static void Identify() => SetCurrentProcessExplicitAppUserModelID(AppId);

    public static void SetIcon(Window window)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Taskbar.ico");
        window.AppWindow.SetTaskbarIcon(path);
        try { SetRelaunchProperties(window, path); }
        catch (Exception e) { System.Diagnostics.Debug.WriteLine(e); }

        if (ExtractIconExW(Shell, IconIndex, out var icon, 0, 1) != 1 || icon == 0) return;
        window.Closed += (_, _) => DestroyIcon(icon);
        window.AppWindow.SetTitleBarIcon(Win32Interop.GetIconIdFromIcon(icon));
    }

    // Keep newly pinned shortcuts consistent with the running taskbar button.
    private static void SetRelaunchProperties(Window window, string path)
    {
        if (Environment.ProcessPath is not { } executable) return;

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        var iid = typeof(IPropertyStore).GUID;
        SHGetPropertyStoreForWindow(hwnd, ref iid, out var store);

        void Set(uint id, string text)
        {
            var key = new PropertyKey { Format = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = id };
            var value = new PropVariant { Type = 31, Text = Marshal.StringToCoTaskMemUni(text) };
            try { store.SetValue(ref key, ref value); }
            finally { Marshal.FreeCoTaskMem(value.Text); }
        }

        // Windows reads relaunch properties when the window AppUserModelID is set.
        Set(2, $"\"{executable}\""); // RelaunchCommand
        Set(3, $"{path},0");       // RelaunchIconResource
        Set(4, "Win Icons");       // RelaunchDisplayNameResource
        Set(5, AppId);             // ID
    }

    [DllImport("shell32.dll", ExactSpelling = true, PreserveSig = false)]
    private static extern void SHGetPropertyStoreForWindow(nint hwnd, ref Guid iid,
        [MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);

    private static readonly (string Title, string Argument)[] Tasks =
    [
        ("Favorites", "--favorites"), ("Essential UI", "--essential-ui"),
        ("Segoe", "--segoe"), ("Curated", "--curated"),
        ("Classic", "--classic"), ("Search", "--search")
    ];

    public static void Publish()
    {
        if (Environment.ProcessPath is not { } executable) return;
        var list = Create<IDestinationList>("77F10CF0-3DB5-4966-B520-B7C54FD35ED6");
        var links = Create<IObjectCollection>("2D3468C1-36A7-43B6-AC24-D3F02FD9607A");
        list.SetAppID(AppId);
        var iid = typeof(IObjectArray).GUID;
        list.BeginList(out _, ref iid, out var removed);
        try
        {
            foreach (var (title, argument) in Tasks)
            {
                var link = Create<IShellLink>("00021401-0000-0000-C000-000000000046");
                link.SetPath(executable);
                link.SetArguments(argument);
                link.SetIconLocation(Shell, IconIndex);
                var properties = (IPropertyStore)link;
                var key = new PropertyKey { Format = new("F29F85E0-4FF9-1068-AB91-08002B27B3D9"), Id = 2 };
                var value = new PropVariant { Type = 31, Text = Marshal.StringToCoTaskMemUni(title) };
                try { properties.SetValue(ref key, ref value); }
                finally { Marshal.FreeCoTaskMem(value.Text); }
                properties.Commit();
                links.AddObject(link);
            }
            list.AddUserTasks((IObjectArray)links);
            list.CommitList();
        }
        catch
        {
            list.AbortList();
            throw;
        }
        finally { if (removed != 0) Marshal.Release(removed); }
    }

    private static T Create<T>(string clsid) =>
        (T)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(clsid), throwOnError: true)!)!;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint ExtractIconExW(string path, int index, out nint large, nint small, uint count);
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint icon);

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct PropertyKey { public Guid Format; public uint Id; }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariant
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public nint Text;
    }

    // Unused slots retain the order from shobjidl_core.h and propsys.h.
    [ComImport, Guid("6332DEBF-87B5-4670-90C0-5E57B408A49E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDestinationList
    {
        void SetAppID([MarshalAs(UnmanagedType.LPWStr)] string id);
        void BeginList(out uint slots, ref Guid iid, out nint removed);
        void AppendCategory();
        void AppendKnownCategory();
        void AddUserTasks(IObjectArray links);
        void CommitList();
        void GetRemovedDestinations();
        void DeleteList();
        void AbortList();
    }

    [ComImport, Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IObjectArray
    {
        void GetCount(out uint count);
        void GetAt(uint index, ref Guid iid, out nint item);
    }

    [ComImport, Guid("5632B1A4-E38A-400A-928A-D4CD63230295"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IObjectCollection
    {
        void GetCount(out uint count);
        void GetAt(uint index, ref Guid iid, out nint item);
        void AddObject([MarshalAs(UnmanagedType.IUnknown)] object item);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount();
        void GetAt();
        void GetValue();
        void SetValue(ref PropertyKey key, ref PropVariant value);
        void Commit();
    }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLink
    {
        void GetPath();
        void GetIDList();
        void SetIDList();
        void GetDescription();
        void SetDescription();
        void GetWorkingDirectory();
        void SetWorkingDirectory();
        void GetArguments();
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);
        void GetHotkey();
        void SetHotkey();
        void GetShowCmd();
        void SetShowCmd();
        void GetIconLocation();
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
        void SetRelativePath();
        void Resolve();
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }
}
