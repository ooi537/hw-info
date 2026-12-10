using System;
using HwInfoCS.Shared;
using Microsoft.UI.Xaml;

namespace HwInfoCS.Client;

public partial class App : Application
{
    private const string AppName = "HwInfoClient";

    private Window? _window;

    public App()
    {
        // 最早期安装崩溃捕获 + 写启动标记（必须在 InitializeComponent 之前）
        CrashLogger.Install(AppName);
        InitializeComponent();
        UnhandledException += OnUnhandledException;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            _window = new MainWindow();
            _window.Activate();
        }
        catch (Exception ex)
        {
            CrashLogger.Log(AppName, "OnLaunched", ex);
            NativeMethods.MessageBox(IntPtr.Zero,
                $"启动失败：\n\n{ex.Message}\n\n详见程序目录下 HwInfo_error.log",
                $"{AppName} 错误");
            Exit();
        }
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        CrashLogger.Log(AppName, "UnhandledException", e.Exception);
        e.Handled = true;
        NativeMethods.MessageBox(IntPtr.Zero,
            $"程序发生未处理异常：\n\n{e.Exception?.Message}\n\n详见程序目录下 HwInfo_error.log",
            $"{AppName} 错误");
        // 客户端默认拦截关闭事件（最小化到托盘），退出前先解除
        (_window as MainWindow)?.Shutdown();
        Exit();
    }
}
