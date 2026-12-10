using System.Runtime.InteropServices;

namespace HwInfoCS.Shared;

/// <summary>Win32 原生接口：XAML 尚不可用时的错误提示、DPI 换算。</summary>
public static class NativeMethods
{
    private const uint MB_OK = 0x00000000;
    private const uint MB_ICONERROR = 0x00000010;
    private const uint MB_ICONINFORMATION = 0x00000040;
    private const uint MB_SETFOREGROUND = 0x00010000;
    private const uint MB_TOPMOST = 0x00040000;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int MessageBoxW(IntPtr hWnd, string lpText, string lpCaption, uint uType);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetDpiForWindow(IntPtr hWnd);

    /// <summary>弹出原生消息框（不依赖 XAML，可在启动失败、窗口尚未创建时使用）。</summary>
    public static void MessageBox(IntPtr owner, string text, string caption, bool error = true)
        => MessageBoxW(owner, text, caption,
            MB_OK | (error ? MB_ICONERROR : MB_ICONINFORMATION) | MB_SETFOREGROUND | MB_TOPMOST);

    /// <summary>窗口当前 DPI 相对 96 的缩放系数（1.0 = 100%，1.5 = 150%）。</summary>
    public static double GetWindowScale(IntPtr hwnd)
    {
        try
        {
            var dpi = GetDpiForWindow(hwnd);
            return dpi > 0 ? dpi / 96.0 : 1.0;
        }
        catch
        {
            return 1.0;   // 旧系统没有 GetDpiForWindow
        }
    }
}
