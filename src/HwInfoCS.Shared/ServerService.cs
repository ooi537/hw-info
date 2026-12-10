using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace HwInfoCS.Shared;

/// <summary>服务端后台：UDP 心跳监听 + 主动 TCP 拉取硬件信息。
/// 可选内嵌一个本地客户端，使服务端机器本身也作为被管理资产上报。</summary>
public sealed class ServerService : IDisposable
{
    private UdpClient? _udp;
    private CancellationTokenSource _cts = new();
    private System.Threading.Timer? _pruneTimer;
    private bool _serverStarted;

    /// <summary>在线客户端字典（Key = IP|HostName）。</summary>
    public ConcurrentDictionary<string, OnlineClient> Clients { get; } = new();

    /// <summary>内嵌本地客户端（可空）。启用后服务端机器也会心跳上报自己。</summary>
    public ClientService? LocalClient { get; private set; }

    /// <summary>客户端上下线/刷新时触发。</summary>
    public event Action? ClientsChanged;

    /// <summary>拉取结果回调（IP, 信息, 是否成功）。</summary>
    public event Action<string, string, bool>? CollectResult;

    public void Start(bool embedLocalClient, ClientSettings? localSettings = null)
    {
        if (!_serverStarted)
        {
            _udp = new UdpClient(NetConst.HeartbeatPort);
            _ = Task.Run(ReceiveLoop);
            _pruneTimer = new System.Threading.Timer(_ => Prune(), null, 3000, 3000);
            _serverStarted = true;
        }
        if (embedLocalClient) StartLocalClient(localSettings);
    }

    /// <summary>启动内嵌本地客户端（服务端机器自身也作为客户端上报）。</summary>
    public void StartLocalClient(ClientSettings? localSettings = null)
    {
        if (LocalClient != null) return;
        var s = localSettings ?? new ClientSettings { ServerIp = "127.0.0.1" };
        LocalClient = new ClientService(s);
        LocalClient.Start();
    }

    /// <summary>停止内嵌本地客户端。</summary>
    public void StopLocalClient()
    {
        LocalClient?.Dispose();
        LocalClient = null;
    }

    private async Task ReceiveLoop()
    {
        while (!_cts.IsCancellationRequested)
        {
            try
            {
                var r = await _udp!.ReceiveAsync(_cts.Token);
                var msg = NetMessage.FromBytes(r.Buffer, r.Buffer.Length);
                if (msg?.Type == MsgType.Heartbeat && msg.Heartbeat != null)
                {
                    var hb = msg.Heartbeat;
                    var ip = r.RemoteEndPoint.Address.ToString();
                    var client = Clients.GetOrAdd($"{ip}|{hb.HostName}",
                        _ => new OnlineClient { Ip = ip, HostName = hb.HostName, CmdPort = hb.CmdPort, UserName = hb.UserName });
                    client.CmdPort = hb.CmdPort;
                    client.UserName = hb.UserName;
                    client.LastSeen = DateTime.Now;
                    ClientsChanged?.Invoke();
                }
            }
            catch { break; }
        }
    }

    private void Prune()
    {
        bool changed = false;
        foreach (var kv in Clients)
        {
            if ((DateTime.Now - kv.Value.LastSeen).TotalSeconds > NetConst.OfflineThresholdSec * 2)
            {
                if (Clients.TryRemove(kv.Key, out _)) changed = true;
            }
        }
        if (changed) ClientsChanged?.Invoke();
    }

    /// <summary>主动向指定客户端拉取硬件信息。同机拉取失败时自动回退 127.0.0.1。
    /// 内部含同步阻塞的网络读写，调用方应放到后台线程执行（见 <see cref="PullAsync"/> 的用法）。</summary>
    public async Task PullAsync(OnlineClient client)
    {
        // 先用客户端上报的 IP，失败则回退本机回环（解决同机/防火墙场景）
        var ok = await TryPull(client, client.Ip, client.CmdPort);
        if (!ok && client.Ip != "127.0.0.1")
            ok = await TryPull(client, "127.0.0.1", client.CmdPort);

        if (!ok) CollectResult?.Invoke(client.Ip, "连接失败/超时", false);
    }

    private async Task<bool> TryPull(OnlineClient client, string ip, int port)
    {
        try
        {
            using var tcp = new TcpClient();
            await Task.Run(() =>
            {
                var task = Task.Run(() => tcp.Connect(ip, port));
                Task.WaitAny(task, Task.Delay(NetConst.TimeoutMs));
            });
            if (!tcp.Connected) return false;

            tcp.ReceiveTimeout = NetConst.TimeoutMs;
            tcp.SendTimeout = NetConst.TimeoutMs;
            using var ns = tcp.GetStream();
            TcpFrame.WriteFrame(ns, NetMessage.CollectReqMsg());
            var resp = TcpFrame.ReadFrame(ns);
            if (resp?.Type == MsgType.CollectResponse && resp.Data != null)
            {
                client.LastData = resp.Data;
                CollectResult?.Invoke(ip, "采集成功", true);
                return true;
            }
            CollectResult?.Invoke(ip, "未收到有效应答", false);
            return false;
        }
        catch (Exception ex)
        {
            CollectResult?.Invoke(ip, ex.Message, false);
            return false;
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _pruneTimer?.Dispose();
        LocalClient?.Dispose();
        _udp?.Dispose();
    }
}
