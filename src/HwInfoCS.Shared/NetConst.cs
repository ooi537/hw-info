namespace HwInfoCS.Shared;

/// <summary>协议与端口常量。</summary>
public static class NetConst
{
    /// <summary>服务端监听客户端 UDP 心跳的端口。</summary>
    public const int HeartbeatPort = 51528;

    /// <summary>客户端监听服务端下发采集指令的 TCP 端口。</summary>
    public const int CommandPort = 51529;

    /// <summary>网络收发超时（毫秒）。</summary>
    public const int TimeoutMs = 3000;

    /// <summary>客户端心跳间隔（秒）。</summary>
    public const int HeartbeatIntervalSec = 5;

    /// <summary>客户端超过该秒数未收到心跳即视为离线。</summary>
    public const int OfflineThresholdSec = 15;

    /// <summary>采集指令标识。</summary>
    public const string CmdCollect = "COLLECT";
}
