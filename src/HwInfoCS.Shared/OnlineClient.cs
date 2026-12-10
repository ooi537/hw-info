using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace HwInfoCS.Shared;

/// <summary>服务端维护的在线客户端。
/// 服务端后台线程直接改这里的实例；界面应持有 <see cref="Clone"/> 出来的副本，
/// 在 UI 线程用 <see cref="CopyFrom"/> 同步，避免后台线程触发界面绑定更新。</summary>
public class OnlineClient : INotifyPropertyChanged
{
    public string HostName { get; set; } = "";
    public string Ip { get; set; } = "";

    private int _cmdPort;
    public int CmdPort
    {
        get => _cmdPort;
        set { _cmdPort = value; OnPropertyChanged(); }
    }

    private string _userName = "";
    public string UserName
    {
        get => _userName;
        set { _userName = value; OnPropertyChanged(); }
    }

    private DateTime _lastSeen;
    public DateTime LastSeen
    {
        get => _lastSeen;
        set
        {
            _lastSeen = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsOnline));
            OnPropertyChanged(nameof(LastSeenText));
            OnPropertyChanged(nameof(OnlineText));
        }
    }

    public bool IsOnline => (DateTime.Now - _lastSeen).TotalSeconds < NetConst.OfflineThresholdSec;

    /// <summary>最后心跳时间文本（HH:mm:ss），WinUI 3 的 Binding 没有 StringFormat，格式在此处生成。</summary>
    public string LastSeenText => _lastSeen == default ? "-" : _lastSeen.ToString("HH:mm:ss");

    /// <summary>在线状态文本。</summary>
    public string OnlineText => IsOnline ? "在线" : "离线";

    private HwInfo? _lastData;
    public HwInfo? LastData
    {
        get => _lastData;
        set
        {
            _lastData = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CollectedText));
        }
    }

    /// <summary>是否已采集过硬件信息（文本）。</summary>
    public string CollectedText => _lastData != null ? "已采集" : "未采集";

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));

    /// <summary>唯一键：IP + 主机名。</summary>
    public string Key => $"{Ip}|{HostName}";

    /// <summary>复制一份独立实例（供界面持有）。</summary>
    public OnlineClient Clone() => new()
    {
        HostName = HostName,
        Ip = Ip,
        CmdPort = CmdPort,
        UserName = UserName,
        LastSeen = LastSeen,
        LastData = LastData
    };

    /// <summary>从服务端记录同步最新状态（应在 UI 线程调用）。</summary>
    public void CopyFrom(OnlineClient other)
    {
        HostName = other.HostName;
        Ip = other.Ip;
        CmdPort = other.CmdPort;
        UserName = other.UserName;
        LastSeen = other.LastSeen;
        LastData = other.LastData;
    }
}
