using System.Text.Json;

namespace HwInfoCS.Shared;

/// <summary>客户端本地配置（持久化为 JSON）。</summary>
public class ClientSettings
{
    public string ServerIp { get; set; } = "255.255.255.255";
    public bool CollectApps { get; set; } = false;
    public string OwnerName { get; set; } = "";
    public string Location { get; set; } = "";
    public string Comment { get; set; } = "";
    public string HostBarcode { get; set; } = "";
    public string MonitorBarcode { get; set; } = "";

    private static readonly string Path = System.IO.Path.Combine(
        AppContext.BaseDirectory, "client_settings.json");

    private static readonly JsonSerializerOptions Opt = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true
    };

    public static ClientSettings Load()
    {
        try
        {
            return System.IO.File.Exists(Path)
                ? JsonSerializer.Deserialize<ClientSettings>(System.IO.File.ReadAllText(Path), Opt) ?? new()
                : new();
        }
        catch { return new(); }
    }

    public void Save()
    {
        try { System.IO.File.WriteAllText(Path, JsonSerializer.Serialize(this, Opt)); }
        catch { }
    }
}
