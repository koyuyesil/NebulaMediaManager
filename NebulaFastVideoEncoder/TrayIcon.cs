using System.Runtime.InteropServices;
using Windows.Graphics;

namespace NebulaFastVideoEncoder;

/// <summary>Bildirim alanı simgesi. Sol tık pencereyi, sağ tık menüyü açar. Tıklama iletilerini ana pencereye bağlanarak alır.</summary>
internal sealed class TrayIcon : IDisposable
{
    private const uint CallbackMessage = 0x8000 + 1; // WM_APP + 1
    private const int LeftUp = 0x0202, RightUp = 0x0205;
    private const uint Add = 0, Modify = 1, Delete = 2;
    private const uint FlagMessage = 1, FlagIcon = 2, FlagTip = 4, FlagInfo = 16;

    private readonly nint _window, _icon;
    private readonly SubclassProc _proc; // GC toplamasın diye alanda tutulur
    private readonly uint _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private readonly Action _open, _menu;
    private string _tip;

    public TrayIcon(nint window, string iconPath, string tip, Action open, Action menu)
    {
        (_window, _tip, _open, _menu, _proc) = (window, tip, open, menu, OnMessage);
        _icon = LoadImage(0, iconPath, 1, GetSystemMetrics(49), GetSystemMetrics(50), 0x10);
        SetWindowSubclass(window, _proc, 1, 0);
        Send(Add, FlagMessage | FlagIcon | FlagTip);
    }

    public void SetTip(string tip)
    {
        if (tip == _tip) return;
        _tip = tip;
        Send(Modify, FlagTip);
    }

    public void Notify(string title, string text) => Send(Modify, FlagInfo, title, text);

    /// <summary>Simgenin ekrandaki yeri; gizliyse null.</summary>
    public RectInt32? Bounds
    {
        get
        {
            var id = new IconId { Size = Marshal.SizeOf<IconId>(), Window = _window, Id = 1 };
            return Shell_NotifyIconGetRect(ref id, out var r) == 0 ? new RectInt32(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top) : null;
        }
    }

    public void Dispose()
    {
        Send(Delete, 0);
        RemoveWindowSubclass(_window, _proc, 1);
        DestroyIcon(_icon);
    }

    private nint OnMessage(nint window, uint message, nint wParam, nint lParam, nuint id, nuint data)
    {
        if (message == CallbackMessage && (int)lParam == LeftUp) { _open(); return 0; }
        if (message == CallbackMessage && (int)lParam == RightUp) { _menu(); return 0; }
        // Gezgin yeniden başlarsa simge kaybolur.
        if (message == _taskbarCreated) Send(Add, FlagMessage | FlagIcon | FlagTip);
        return DefSubclassProc(window, message, wParam, lParam);
    }

    private void Send(uint action, uint flags, string title = "", string text = "")
    {
        var data = new IconData
        {
            Size = Marshal.SizeOf<IconData>(), Window = _window, Id = 1, Flags = flags, Callback = CallbackMessage, Icon = _icon,
            Tip = Cut(_tip, 127), Info = Cut(text, 255), InfoTitle = Cut(title, 63),
        };
        Shell_NotifyIcon(action, ref data);
        static string Cut(string s, int max) => s.Length <= max ? s : s[..max];
    }

    private delegate nint SubclassProc(nint window, uint message, nint wParam, nint lParam, nuint id, nuint data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct IconData
    {
        public int Size; public nint Window; public uint Id, Flags, Callback; public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags; public Guid Guid; public nint BalloonIcon;
    }
    [StructLayout(LayoutKind.Sequential)] private struct IconId { public int Size; public nint Window; public uint Id; public Guid Guid; }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("shell32", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIcon(uint action, ref IconData data);
    [DllImport("shell32")] private static extern int Shell_NotifyIconGetRect(ref IconId id, out Rect rect);
    [DllImport("comctl32")] private static extern bool SetWindowSubclass(nint window, SubclassProc proc, nuint id, nuint data);
    [DllImport("comctl32")] private static extern bool RemoveWindowSubclass(nint window, SubclassProc proc, nuint id);
    [DllImport("comctl32")] private static extern nint DefSubclassProc(nint window, uint message, nint wParam, nint lParam);
    [DllImport("user32", EntryPoint = "RegisterWindowMessageW", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
    [DllImport("user32", EntryPoint = "LoadImageW", CharSet = CharSet.Unicode)] private static extern nint LoadImage(nint instance, string name, uint type, int width, int height, uint flags);
    [DllImport("user32")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32")] private static extern bool DestroyIcon(nint icon);
    [DllImport("user32")] internal static extern bool SetForegroundWindow(nint window);
    [DllImport("user32")] internal static extern uint GetDpiForWindow(nint window);
}
