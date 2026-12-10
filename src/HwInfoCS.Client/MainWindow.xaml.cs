using System;
using System.IO;
using System.Threading.Tasks;
using HwInfoCS.Common;
using HwInfoCS.Shared;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace HwInfoCS.Client;

public sealed partial class MainWindow : Window
{
    private readonly ClientSettings _settings;
    private readonly ClientService _service;
    private readonly DispatcherQueue _dispatcher;
    private readonly TrayIcon _tray;
    private bool _exiting;
    private bool _cleaned;

    public MainWindow()
    {
        InitializeComponent();

        _dispatcher = DispatcherQueue;
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "rwl.ico");
        WindowHelper.Setup(this, 620, 700, iconPath);

        _settings = ClientSettings.Load();
        _service = new ClientService(_settings);
        _service.OnCollected += info => _dispatcher.TryEnqueue(() => TbPreview.Text = HwInfoText.ToPlainText(info));
        _service.HeartbeatStatus += (ok, msg) => _dispatcher.TryEnqueue(() => UpdateHeartbeat(ok, msg));

        TbServerIp.Text = _settings.ServerIp;
        CbApps.IsChecked = _settings.CollectApps;
        TbOwner.Text = _settings.OwnerName;
        TbLocation.Text = _settings.Location;
        TbHostBarcode.Text = _settings.HostBarcode;
        TbMonitorBarcode.Text = _settings.MonitorBarcode;
        TbComment.Text = _settings.Comment;
        TbLocalIp.Text = string.IsNullOrEmpty(_service.LocalIp) ? "(未知)" : _service.LocalIp;

        // 托盘常驻：关闭按钮只隐藏窗口，右键菜单"退出"才真正结束
        _tray = new TrayIcon(WinRT.Interop.WindowNative.GetWindowHandle(this), "HwInfo 客户端", iconPath);
        _tray.DoubleClick += ShowMainWindow;
        _tray.MenuItemClicked += OnTrayCommand;
        AppWindow.Closing += OnClosing;
        Closed += (_, _) => Cleanup();

        _service.Start();
        TbCmdPort.Text = _service.LocalCmdPort.ToString();
    }

    private void UpdateHeartbeat(bool ok, string message)
    {
        TbHeartbeat.Text = ok ? $"心跳：{message}" : $"心跳失败：{message}";
        TbHeartbeat.Foreground = (Brush)Application.Current.Resources[ok ? "AccentTextBrush" : "WarnTextBrush"];
    }

    private async void BtnSave_Click(object sender, RoutedEventArgs e)
    {
        _settings.ServerIp = string.IsNullOrWhiteSpace(TbServerIp.Text) ? "255.255.255.255" : TbServerIp.Text.Trim();
        _settings.CollectApps = CbApps.IsChecked == true;
        _settings.OwnerName = TbOwner.Text.Trim();
        _settings.Location = TbLocation.Text.Trim();
        _settings.HostBarcode = TbHostBarcode.Text.Trim();
        _settings.MonitorBarcode = TbMonitorBarcode.Text.Trim();
        _settings.Comment = TbComment.Text.Trim();
        _settings.Save();
        await ShowMessageAsync("已保存。下次心跳将使用新配置。", "提示");
    }

    private void ShowMainWindow()
    {
        AppWindow.Show(true);
        if (AppWindow.Presenter is OverlappedPresenter presenter) presenter.Restore();
    }

    private void OnTrayCommand(int command)
    {
        switch (command)
        {
            case TrayIcon.CommandShow:
                ShowMainWindow();
                break;
            case TrayIcon.CommandExit:
                _exiting = true;
                Cleanup();
                Application.Current.Exit();
                break;
        }
    }

    /// <summary>释放托盘图标与后台服务（只执行一次）。</summary>
    private void Cleanup()
    {
        if (_cleaned) return;
        _cleaned = true;
        _tray.Dispose();
        _service.Dispose();
    }

    /// <summary>程序异常退出前调用：停止拦截关闭事件并释放资源。</summary>
    internal void Shutdown()
    {
        _exiting = true;
        Cleanup();
    }

    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_exiting) return;
        // 关闭按钮 = 最小化到托盘
        args.Cancel = true;
        AppWindow.Hide();
    }

    private async Task ShowMessageAsync(string message, string title)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            CloseButtonText = "确定",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = RootGrid.XamlRoot
        };
        await dialog.ShowAsync();
    }
}
