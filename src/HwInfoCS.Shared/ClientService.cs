using System.Net;
using System.Net.Sockets;

namespace HwInfoCS.Shared;

/// <summary>客户端后台服务：定时心跳上报 + 监听服务端采集指令。
/// 不依赖任何 UI，可被客户端程序和服务端（内嵌本地客户端）共用。</summary>
public sealed class ClientService : IDisposable
{
    private readonly ClientSettings _settings;
    private UdpClient? _udp;
    private TcpListener? _listener;
    private System.Threading.Timer? _hbTimer;
    private CancellationTokenSource _cts = new();

    public string LocalIp { get; }
    public int LocalCmdPort { get; private set; } = NetConst.CommandPort;
    public DateTime LastHeartbeatSent { get; private set; }

    /// <summary>心跳发送结果（成功/异常信息），供 UI 展示状态。</summary>
    public event Action<bool, string>? HeartbeatStatus;

    /// <summary>采集被请求时触发。</summary>
    public event Action<HwInfo>? OnCollected;

    public ClientService(ClientSettings settings)
    {
        _settings = settings;
        LocalIp = SysinfoCollector.GetLocalIp();
    }

    public void Start()
    {
        StartCommandListener();
        _hbTimer = new System.Threading.Timer(SendHeartbeat, null, 0,
            NetConst.HeartbeatIntervalSec * 1000);
    }

    private void SendHeartbeat(object? _)
    {
        try
        {
            _udp ??= CreateUdp();
            var hb = new HeartbeatInfo
            {
                HostName = Environment.MachineName,
                Ip = LocalIp,
                CmdPort = LocalCmdPort,
                UserName = Environment.UserName,
                Timestamp = DateTime.Now
            };
            var bytes = System.Text.Encoding.UTF8.GetBytes(NetMessage.HeartbeatMsg(hb).ToJson());
            _udp.Send(bytes, bytes.Length, _settings.ServerIp, NetConst.HeartbeatPort);
            LastHeartbeatSent = DateTime.Now;
            HeartbeatStatus?.Invoke(true, $"已上报 {DateTime.Now:HH:mm:ss}");
        }
        catch (Exception ex)
        {
            HeartbeatStatus?.Invoke(false, ex.Message);
        }
    }

    private UdpClient CreateUdp()
    {
        var udp = new UdpClient();
        udp.EnableBroadcast = true; // 允许向 255.255.255.255 广播
        udp.Client.SendTimeout = NetConst.TimeoutMs;
        return udp;
    }

    private async void StartCommandListener()
    {
        for (int i = 0; i < 10; i++)
        {
            try
            {
                _listener = new TcpListener(IPAddress.Any, LocalCmdPort);
                _listener.Start();
                break;
            }
            catch { LocalCmdPort++; _listener = null; }
        }
        if (_listener == null) { HeartbeatStatus?.Invoke(false, "指令端口占用"); return; }

        _ = Task.Run(async () =>
        {
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                    var client = await _listener.AcceptTcpClientAsync(_cts.Token);
                    _ = Task.Run(() => HandleClient(client));
                }
                catch { break; }
            }
        });
    }

    private void HandleClient(TcpClient client)
    {
        try
        {
            client.ReceiveTimeout = NetConst.TimeoutMs;
            client.SendTimeout = NetConst.TimeoutMs;
            using var ns = client.GetStream();
            var req = TcpFrame.ReadFrame(ns);
            if (req?.Type == MsgType.CollectRequest)
            {
                var info = SysinfoCollector.Collect(_settings.CollectApps);
                info.OwnerName = _settings.OwnerName;
                info.Location = _settings.Location;
                info.Comment = _settings.Comment;
                info.HostBarcode = _settings.HostBarcode;
                info.MonitorBarcode = _settings.MonitorBarcode;
                OnCollected?.Invoke(info);
                TcpFrame.WriteFrame(ns, NetMessage.CollectRespMsg(info));
            }
        }
        catch { }
        finally { client.Close(); }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _hbTimer?.Dispose();
        _udp?.Dispose();
        _listener?.Stop();
    }
}
