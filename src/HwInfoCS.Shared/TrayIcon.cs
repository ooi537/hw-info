using System.Runtime.InteropServices;

namespace HwInfoCS.Shared;

/// <summary>
/// 纯 Win32 实现的系统托盘图标（WinUI 3 没有内置的 NotifyIcon）。
/// 通过子类化窗口过程接收托盘消息，右键弹出 Win32 菜单。
/// 必须在创建窗口的 UI 线程上构造和释放。
/// </summary>
public sealed class TrayIcon : IDisposable
{
    /// <summary>菜单命令：显示主窗口。</summary>
    public const int CommandShow = 1001;

    /// <summary>菜单命令：退出。</summary>
    public const int CommandExit = 1002;

    private const int WM_NULL = 0x0000;
    private const int WM_APP = 0x8000;
    private const int WM_TRAYICON = WM_APP + 1;      // 托盘图标回调消息
    private const int WM_TRAYCOMMAND = WM_APP + 2;    // 菜单命令（异步投递，避免在菜单模态循环内执行）
    private const int WM_LBUTTONDBLCLK = 0x0203;
    private const int WM_RBUTTONUP = 0x0205;
    private const int WM_CONTEXTMENU = 0x007B;

    private const int GWLP_WNDPROC = -4;

    private const uint NIM_ADD = 0x00000000;
    private const uint NIM_MODIFY = 0x00000001;
    private const uint NIM_DELETE = 0x00000002;
    private const uint NIF_MESSAGE = 0x00000001;
    private const uint NIF_ICON = 0x00000002;
    private const uint NIF_TIP = 0x00000004;

    private const uint MF_STRING = 0x00000000;
    private const uint MF_SEPARATOR = 0x00000800;
    private const uint TPM_RIGHTBUTTON = 0x0002;
    private const uint TPM_NONOTIFY = 0x0080;
    private const uint TPM_RETURNCMD = 0x0100;

    private const uint IMAGE_ICON = 1;
    private const uint LR_LOADFROMFILE = 0x00000010;
    private const uint LR_DEFAULTSIZE = 0x00000040;
    private static readonly IntPtr IDI_APPLICATION = (IntPtr)32512;

    private readonly IntPtr _hwnd;
    private readonly WndProc _wndProc;       // 必须持有委托引用，否则回调会被 GC 回收
    private readonly IntPtr _oldWndProc;
    private readonly IntPtr _icon;
    private readonly bool _ownsIcon;
    private bool _disposed;

    /// <summary>双击托盘图标。</summary>
    public event Action? DoubleClick;

    /// <summary>点击右键菜单项（参数为 <see cref="CommandShow"/> / <see cref="CommandExit"/>）。</summary>
    public event Action<int>? MenuItemClicked;

    public TrayIcon(IntPtr hwnd, string tip, string? iconPath = null)
    {
        _hwnd = hwnd;
        (_icon, _ownsIcon) = LoadIconHandle(iconPath);
        _wndProc = WndProcHandler;
        _oldWndProc = SetWindowLongPtr(_hwnd, GWLP_WNDPROC, Marshal.GetFunctionPointerForDelegate(_wndProc));

        var data = BuildData(tip);
        Shell_NotifyIcon(NIM_ADD, ref data);
    }

    /// <summary>更新鼠标悬停提示文字。</summary>
    public void SetTip(string tip)
    {
        if (_disposed) return;
        var data = BuildData(tip);
        Shell_NotifyIcon(NIM_MODIFY, ref data);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        var data = BuildData("");
        Shell_NotifyIcon(NIM_DELETE, ref data);

        if (_oldWndProc != IntPtr.Zero)
            SetWindowLongPtr(_hwnd, GWLP_WNDPROC, _oldWndProc);

        if (_ownsIcon && _icon != IntPtr.Zero)
            DestroyIcon(_icon);
    }

    private IntPtr WndProcHandler(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_TRAYICON)
        {
            var mouseMsg = lParam.ToInt32();
            if (mouseMsg == WM_LBUTTONDBLCLK)
            {
                DoubleClick?.Invoke();
                return IntPtr.Zero;
            }
            if (mouseMsg == WM_RBUTTONUP)
            {
                ShowMenu();
                return IntPtr.Zero;
            }
            return IntPtr.Zero;
        }

        if (msg == WM_CONTEXTMENU)
        {
            ShowMenu();
            return IntPtr.Zero;
        }

        if (msg == WM_TRAYCOMMAND)
        {
            MenuItemClicked?.Invoke((int)wParam);
            return IntPtr.Zero;
        }

        return CallWindowProc(_oldWndProc, hWnd, msg, wParam, lParam);
    }

    private void ShowMenu()
    {
        var menu = CreatePopupMenu();
        if (menu == IntPtr.Zero) return;

        try
        {
            AppendMenu(menu, MF_STRING, (IntPtr)CommandShow, "显示主窗口");
            AppendMenu(menu, MF_SEPARATOR, IntPtr.Zero, null);
            AppendMenu(menu, MF_STRING, (IntPtr)CommandExit, "退出");

            if (!GetCursorPos(out var pt)) pt = new POINT();

            // 必须先把窗口置前，否则菜单在点击别处时不会自动消失
            SetForegroundWindow(_hwnd);
            var cmd = TrackPopupMenu(menu, TPM_RIGHTBUTTON | TPM_RETURNCMD | TPM_NONOTIFY,
                pt.X, pt.Y, 0, _hwnd, IntPtr.Zero);

            if (cmd != 0)
                PostMessage(_hwnd, WM_TRAYCOMMAND, (IntPtr)cmd, IntPtr.Zero);
        }
        finally
        {
            DestroyMenu(menu);
            PostMessage(_hwnd, WM_NULL, IntPtr.Zero, IntPtr.Zero);
        }
    }

    private NOTIFYICONDATA BuildData(string tip) => new()
    {
        cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
        hWnd = _hwnd,
        uID = 1,
        uFlags = (int)(NIF_MESSAGE | NIF_ICON | NIF_TIP),
        uCallbackMessage = WM_TRAYICON,
        hIcon = _icon,
        szTip = tip ?? "",
        szInfo = "",
        szInfoTitle = ""
    };

    private static (IntPtr Icon, bool Owned) LoadIconHandle(string? iconPath)
    {
        if (!string.IsNullOrEmpty(iconPath) && File.Exists(iconPath))
        {
            var h = LoadImage(IntPtr.Zero, iconPath, IMAGE_ICON, 0, 0, LR_LOADFROMFILE | LR_DEFAULTSIZE);
            if (h != IntPtr.Zero) return (h, true);
        }
        // 兜底：系统默认应用图标（共享图标，不能销毁）
        return (LoadIcon(IntPtr.Zero, IDI_APPLICATION), false);
    }

    private delegate IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    /// <summary>NOTIFYICONDATAW（字段顺序与 shellapi.h 一致）。</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID;
        public int uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public int dwState;
        public int dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public int uVersion;     // 与 uTimeout 共用联合体
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public int dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Shell_NotifyIcon(uint dwMessage, ref NOTIFYICONDATA lpData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadImage(IntPtr hinst, string lpszName, uint uType, int cxDesired, int cyDesired, uint fuLoad);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr LoadIcon(IntPtr hInstance, IntPtr lpIconName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool AppendMenu(IntPtr hMenu, uint uFlags, IntPtr uIDNewItem, string? lpNewItem);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int TrackPopupMenu(IntPtr hMenu, uint uFlags, int x, int y, int nReserved, IntPtr hWnd, IntPtr prcRect);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr newLong) =>
        IntPtr.Size == 8
            ? SetWindowLongPtr64(hWnd, nIndex, newLong)
            : (IntPtr)SetWindowLong32(hWnd, nIndex, newLong.ToInt32());
}
