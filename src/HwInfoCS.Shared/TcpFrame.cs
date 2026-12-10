using System.Net.Sockets;

namespace HwInfoCS.Shared;

/// <summary>TCP 长度前缀帧工具：4 字节 int32 长度 + JSON 负载。</summary>
public static class TcpFrame
{
    public static void WriteFrame(NetworkStream stream, NetMessage msg)
    {
        var payload = System.Text.Encoding.UTF8.GetBytes(msg.ToJson());
        var lenBytes = BitConverter.GetBytes(payload.Length);
        stream.Write(lenBytes, 0, 4);
        stream.Write(payload, 0, payload.Length);
        stream.Flush();
    }

    /// <summary>读取一帧，超时由调用方设置。返回 null 表示连接异常或超时。</summary>
    public static NetMessage? ReadFrame(NetworkStream stream)
    {
        var lenBuf = ReadExact(stream, 4);
        if (lenBuf == null) return null;
        var len = BitConverter.ToInt32(lenBuf, 0);
        if (len <= 0 || len > 10 * 1024 * 1024) return null;
        var buf = ReadExact(stream, len);
        return buf == null ? null : NetMessage.FromBytes(buf, len);
    }

    private static byte[]? ReadExact(NetworkStream stream, int count)
    {
        var buf = new byte[count];
        int read = 0;
        while (read < count)
        {
            int n = stream.Read(buf, read, count - read);
            if (n == 0) return null;
            read += n;
        }
        return buf;
    }
}
