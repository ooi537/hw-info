using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using HwInfoCS.Common;
using HwInfoCS.Shared;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace HwInfoCS.Server;

public sealed partial class MainWindow : Window
{
    private readonly ServerService _service = new();

    /// <summary>界面持有的客户端副本（只在 UI 线程上修改），与服务端后台字典中的记录分开。</summary>
    private readonly ObservableCollection<OnlineClient> _clients = new();

    private readonly DispatcherQueue _dispatcher;
    private bool _ready;

    public MainWindow()
    {
        InitializeComponent();

        _dispatcher = DispatcherQueue;
        WindowHelper.Setup(this, 1240, 740, Path.Combine(AppContext.BaseDirectory, "Assets", "rwl.ico"));

        LvClients.ItemsSource = _clients;
        _service.ClientsChanged += () => _dispatcher.TryEnqueue(RefreshClients);
        _service.CollectResult += (ip, msg, ok) => _dispatcher.TryEnqueue(() => OnCollectResult(ip, msg, ok));
        Closed += (_, _) => _service.Dispose();

        try
        {
            _service.Start(CbLocalClient.IsChecked == true);
            TbStatus.Text = $"监听 UDP:{NetConst.HeartbeatPort} 已启动";
        }
        catch (Exception ex)
        {
            TbStatus.Text = "启动失败：" + ex.Message;
        }

        _ready = true;
    }

    private void CbLocalClient_Changed(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;   // XAML 里 IsChecked="True" 的初始化赋值不处理
        var enable = CbLocalClient.IsChecked == true;
        if (enable) _service.StartLocalClient();
        else _service.StopLocalClient();
        TbLog.Text = $"[{DateTime.Now:HH:mm:ss}] 本机客户端模式：{(enable ? "已开启" : "已关闭")}";
    }

    private void RefreshClients()
    {
        var records = _service.Clients.Values.ToList();

        // 移除已不在服务端字典中的
        for (int i = _clients.Count - 1; i >= 0; i--)
            if (records.All(r => r.Key != _clients[i].Key))
                _clients.RemoveAt(i);

        // 新增 / 同步
        foreach (var r in records)
        {
            var vm = _clients.FirstOrDefault(c => c.Key == r.Key);
            if (vm == null) _clients.Add(r.Clone());
            else vm.CopyFrom(r);
        }

        TbClientsHint.Visibility = _clients.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        TbStatus.Text = $"在线客户端：{_clients.Count}    监听 UDP:{NetConst.HeartbeatPort}";
    }

    private void LvClients_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateDetail();

    private void UpdateDetail()
    {
        if (LvClients.SelectedItem is not OnlineClient c || c.LastData == null)
        {
            LvDetail.ItemsSource = null;
            TbDetailHint.Visibility = Visibility.Visible;
            return;
        }
        LvDetail.ItemsSource = HwInfoText.ToRows(c.LastData);
        TbDetailHint.Visibility = Visibility.Collapsed;
    }

    private void OnCollectResult(string ip, string message, bool ok)
    {
        TbLog.Text = $"[{DateTime.Now:HH:mm:ss}] {ip} → {message}";
        if (!ok) return;

        // 采集结果先写入服务端记录，这里同步到界面副本
        if (LvClients.SelectedItem is OnlineClient vm && _service.Clients.TryGetValue(vm.Key, out var record))
            vm.CopyFrom(record);
        UpdateDetail();
    }

    private async void BtnCollect_Click(object sender, RoutedEventArgs e)
    {
        if (LvClients.SelectedItem is not OnlineClient vm)
        {
            await ShowMessageAsync("请先在列表中选中一个客户端。", "提示");
            return;
        }
        if (!_service.Clients.TryGetValue(vm.Key, out var record))
        {
            await ShowMessageAsync("该客户端已离线，请刷新列表后重试。", "提示");
            return;
        }

        TbLog.Text = $"[{DateTime.Now:HH:mm:ss}] 正在向 {record.Ip}:{record.CmdPort} 拉取…";
        BtnCollect.IsEnabled = false;
        try
        {
            // PullAsync 内部有同步阻塞的网络读写，放到后台线程，避免卡住界面
            await Task.Run(() => _service.PullAsync(record));
        }
        finally
        {
            BtnCollect.IsEnabled = true;
        }
    }

    private void BtnRefresh_Click(object sender, RoutedEventArgs e) => RefreshClients();

    private async void BtnExportOne_Click(object sender, RoutedEventArgs e)
    {
        if (LvClients.SelectedItem is not OnlineClient c || c.LastData == null)
        {
            await ShowMessageAsync("请先选中已采集的客户端。", "提示");
            return;
        }
        await ExportCsvAsync(new[] { c.LastData }, $"{c.HostName}_{c.Ip}");
    }

    private async void BtnExportAll_Click(object sender, RoutedEventArgs e)
    {
        var datas = _clients.Where(c => c.LastData != null).Select(c => c.LastData!).ToList();
        if (datas.Count == 0)
        {
            await ShowMessageAsync("尚无已采集的数据。", "提示");
            return;
        }
        await ExportCsvAsync(datas, "all");
    }

    private async Task ExportCsvAsync(IReadOnlyList<HwInfo> datas, string nameHint)
    {
        var picker = new FileSavePicker
        {
            SuggestedFileName = $"HwInfo_{nameHint}_{DateTime.Now:yyyyMMdd_HHmmss}.csv",
            SuggestedStartLocation = PickerLocationId.Desktop
        };
        picker.FileTypeChoices.Add("CSV 文档", new[] { ".csv" });

        // 非打包应用需要把选择器挂到窗口上
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));

        var file = await picker.PickSaveFileAsync();
        if (file == null) return;

        try
        {
            // 带 BOM 的 UTF-8，Excel 双击可直接正确显示中文
            File.WriteAllText(file.Path, HwInfoCsv.Build(datas), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            TbLog.Text = $"已导出：{file.Path}";
        }
        catch (Exception ex)
        {
            await ShowMessageAsync($"导出失败：{ex.Message}", "错误");
        }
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
