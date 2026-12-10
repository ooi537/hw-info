using System.Text.Json;

namespace HwInfoCS.Shared;

/// <summary>通信协议消息类型。</summary>
public enum MsgType { Heartbeat, CollectRequest, CollectResponse, Error }

/// <summary>通信报文信封。服务端与客户端之间所有交互均序列化为此结构的 JSON。</summary>
public class NetMessage
{
    public MsgType Type { get; set; }

    /// <summary>心跳：客户端身份信息（HostName / Ip / CmdPort / UserName / Timestamp）。</summary>
    public HeartbeatInfo? Heartbeat { get; set; }

    /// <summary>采集应答：硬件信息。</summary>
    public HwInfo? Data { get; set; }

    /// <summary>错误描述（Type=Error 时）。</summary>
    public string? Message { get; set; }

    private static readonly JsonSerializerOptions JsonOpt = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOpt);

    public static NetMessage? FromJson(string text) =>
        string.IsNullOrWhiteSpace(text) ? null : JsonSerializer.Deserialize<NetMessage>(text, JsonOpt);

    public static byte[] ToBytes(NetMessage m) => System.Text.Encoding.UTF8.GetBytes(m.ToJson());

    public static NetMessage? FromBytes(byte[] buf, int len) =>
        FromJson(System.Text.Encoding.UTF8.GetString(buf, 0, len));

    public static NetMessage HeartbeatMsg(HeartbeatInfo hb) => new() { Type = MsgType.Heartbeat, Heartbeat = hb };
    public static NetMessage CollectReqMsg() => new() { Type = MsgType.CollectRequest };
    public static NetMessage CollectRespMsg(HwInfo d) => new() { Type = MsgType.CollectResponse, Data = d };
    public static NetMessage ErrorMsg(string msg) => new() { Type = MsgType.Error, Message = msg };
}

/// <summary>客户端心跳上报的身份信息。</summary>
public class HeartbeatInfo
{
    public string HostName { get; set; } = "";
    public string Ip { get; set; } = "";
    public int CmdPort { get; set; }
    public string UserName { get; set; } = "";
    public DateTime Timestamp { get; set; }
}
