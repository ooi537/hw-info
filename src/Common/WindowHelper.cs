using System;
using HwInfoCS.Shared;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace HwInfoCS.Common;

/// <summary>WinUI 3 窗口的初始化：按 DPI 换算尺寸、居中、深色标题栏、图标。
/// WinUI 3 的 Window 没有 Width/Height/WindowStartupLocation，这些都要通过 AppWindow 设置。</summary>
internal static class WindowHelper
{
    /// <param name="window">目标窗口（已调用 InitializeComponent）。</param>
    /// <param name="width">窗口宽度，96 DPI 下的逻辑像素。</param>
    /// <param name="height">窗口高度，96 DPI 下的逻辑像素。</param>
    /// <param name="iconPath">窗口图标文件路径（.ico），可为空。</param>
    public static void Setup(Window window, int width, int height, string? iconPath = null)
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        var appWindow = window.AppWindow;

        // Mica 窗口背景（不支持的系统会自动退回纯色）
        window.SystemBackdrop = new MicaBackdrop();

        // AppWindow 的尺寸单位是物理像素，这里按窗口当前 DPI 换算
        var scale = NativeMethods.GetWindowScale(hwnd);
        var area = DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Nearest);
        var work = area.WorkArea;

        var w = Math.Min((int)Math.Round(width * scale), work.Width);
        var h = Math.Min((int)Math.Round(height * scale), work.Height);
        appWindow.Resize(new SizeInt32(w, h));
        appWindow.Move(new PointInt32(work.X + (work.Width - w) / 2, work.Y + (work.Height - h) / 2));

        ApplyDarkTitleBar(appWindow);

        if (!string.IsNullOrEmpty(iconPath))
        {
            try { appWindow.SetIcon(iconPath); }
            catch { /* 图标缺失或格式不支持时沿用系统默认图标 */ }
        }
    }

    /// <summary>把系统标题栏改成与深色界面一致的配色。</summary>
    private static void ApplyDarkTitleBar(AppWindow appWindow)
    {
        try
        {
            var t = appWindow.TitleBar;
            t.BackgroundColor = Rgb(0x1E, 0x1E, 0x1E);
            t.ForegroundColor = Rgb(0xE6, 0xE6, 0xE6);
            t.InactiveBackgroundColor = Rgb(0x1E, 0x1E, 0x1E);
            t.InactiveForegroundColor = Rgb(0x9A, 0x9A, 0x9A);
            t.ButtonBackgroundColor = Rgb(0, 0, 0, 0);
            t.ButtonForegroundColor = Rgb(0xE6, 0xE6, 0xE6);
            t.ButtonHoverBackgroundColor = Rgb(0x3A, 0x3A, 0x3A);
            t.ButtonPressedBackgroundColor = Rgb(0x4A, 0x4A, 0x4A);
            t.ButtonInactiveBackgroundColor = Rgb(0, 0, 0, 0);
            t.ButtonInactiveForegroundColor = Rgb(0x9A, 0x9A, 0x9A);
        }
        catch { /* 旧系统不支持标题栏着色时忽略 */ }
    }

    private static Windows.UI.Color Rgb(byte r, byte g, byte b, byte a = 255)
        => Windows.UI.Color.FromArgb(a, r, g, b);
}
