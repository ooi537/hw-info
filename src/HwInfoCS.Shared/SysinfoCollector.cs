using System.Diagnostics;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace HwInfoCS.Shared;

/// <summary>基于 WMI + 注册表 + EDID 的硬件信息采集器（Windows）。</summary>
public static class SysinfoCollector
{
    /// <summary>采集全部硬件信息。app=true 时附带已安装应用程序列表。</summary>
    public static HwInfo Collect(bool app = false)
    {
        return new HwInfo
        {
            MachineName = Environment.MachineName,
            UserName = Environment.UserName,
            Os = Wmi("SELECT Caption,OSArchitecture,Version FROM Win32_OperatingSystem"),
            OsInstallDate = GetOsInstallDate(),
            Product = RegValue(@"HARDWARE\DESCRIPTION\System\BIOS", "SystemProductName"),
            SerialNumber = Wmi("SELECT SerialNumber FROM Win32_BIOS"),
            BiosDate = RegValue(@"HARDWARE\DESCRIPTION\System\BIOS", "BIOSReleaseDate"),
            BiosVersion = Wmi("SELECT Version,ReleaseDate FROM Win32_BIOS"),
            Cpu = Wmi("SELECT Name FROM Win32_Processor"),
            BaseBoard = Wmi("SELECT Manufacturer,Product FROM Win32_BaseBoard"),
            Memory = Wmi("SELECT Manufacturer,PartNumber,Capacity FROM Win32_PhysicalMemory"),
            Disk = Wmi("SELECT Caption,Size FROM Win32_DiskDrive WHERE MediaType LIKE 'Fixed hard disk%'"),
            DiskSN = Wmi("SELECT SerialNumber FROM Win32_DiskDrive WHERE MediaType LIKE 'Fixed hard disk%'"),
            Video = Wmi("SELECT Caption FROM Win32_VideoController WHERE NOT PNPDeviceID LIKE 'ROOT%'"),
            Monitor = GetMonitorInfo(),
            Printer = Wmi("SELECT Name FROM Win32_Printer WHERE PortName LIKE 'USB%'"),
            NetworkAdapter = Wmi("SELECT Name FROM Win32_NetworkAdapter WHERE NetEnabled=true AND NOT Caption LIKE '%virtual%'"),
            Ip = GetIp(),
            Mac = Wmi("SELECT MACAddress FROM Win32_NetworkAdapterConfiguration WHERE IPEnabled=true AND NOT Caption LIKE '%virtual%'"),
            Apps = app ? GetApps() : "",
            CollectTime = DateTime.Now
        };
    }

    private static string GetOsInstallDate()
    {
        var v = Wmi("SELECT InstallDate FROM Win32_OperatingSystem"); // 20151030112006.000000+480
        return v.Length >= 8 ? $"{v.Substring(4, 2)}/{v.Substring(6, 2)}/{v.Substring(0, 4)}" : "";
    }

    private static string GetMonitorInfo()
    {
        var deviceIDs = Wmi("SELECT PNPDeviceID FROM Win32_PnPEntity WHERE ClassGuid='{4d36e96e-e325-11ce-bfc1-08002be10318}'")
                        .Split('|', StringSplitOptions.RemoveEmptyEntries);
        var names = new List<string>();
        foreach (var id in deviceIDs)
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\{id}\Device Parameters");
                if (key?.GetValue("EDID") is byte[] edid)
                {
                    foreach (var fb in new byte[] { 0x4B, 0x5D, 0x6F })
                    {
                        if (edid.Length > fb + 15 && edid[fb] == 0xFC)
                        {
                            var seg = edid.Skip(fb + 2).Take(13).ToArray();
                            names.Add(Encoding.UTF8.GetString(seg).Trim());
                        }
                    }
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }
        return names.Count > 0
            ? string.Join("|", names)
            : Wmi("SELECT Name FROM Win32_DesktopMonitor");
    }

    private static string GetIp()
    {
        var ips = Wmi("SELECT IPAddress FROM Win32_NetworkAdapterConfiguration WHERE IPEnabled=true AND NOT Caption LIKE '%virtual%'");
        var v4 = ips.Split('|', StringSplitOptions.RemoveEmptyEntries)
                    .Where(i => Regex.IsMatch(i, @"^\d+\.\d+\.\d+\.\d+"));
        return string.Join("|", v4);
    }

    private static string GetApps()
    {
        var paths = new[]
        {
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall",
            @"SOFTWARE\Wow6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
        };
        var list = new List<string>();
        foreach (var path in paths)
        {
            try
            {
                using var root = Registry.LocalMachine.OpenSubKey(path);
                if (root == null) continue;
                foreach (var sub in root.GetSubKeyNames())
                {
                    using var k = root.OpenSubKey(sub);
                    if (k?.GetValue("DisplayName") is string name)
                        list.Add(name.Trim().Trim('\0'));
                }
            }
            catch { }
        }
        list.Sort();
        return string.Join("|", list.Distinct());
    }

    private static string RegValue(string path, string name)
    {
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(path);
            return k?.GetValue(name)?.ToString() ?? "";
        }
        catch { return ""; }
    }

    private static string Wmi(string query)
    {
        var list = new List<string>();
        try
        {
            using var searcher = new ManagementObjectSearcher(query);
            foreach (var mo in searcher.Get().Cast<ManagementObject>())
            {
                var parts = new List<string>();
                foreach (var prop in mo.Properties)
                {
                    if (prop.Value == null) continue;
                    object v = prop.IsArray
                        ? string.Join("|", (prop.Value as string[]) ?? Array.Empty<string>())
                        : prop.Value;

                    if (prop.Name is "Size" or "Capacity")
                        v = FormatSize(Convert.ToInt64(v));

                    parts.Add(Convert.ToString(v)?.Trim() ?? "");
                    if (prop.Name == "Size") parts.Reverse();
                }
                list.Add(string.Join(" ", parts));
            }
        }
        catch (Exception ex) { Debug.WriteLine(ex.Message); }
        return string.Join("|", list);
    }

    private static string FormatSize(long bytes)
    {
        string[] unit = { "B", "K", "M", "G", "T", "P" };
        int i = 0;
        while (bytes >= 1000 && i < unit.Length - 1) { bytes /= 1000; i++; }
        return $"[{bytes}{unit[i]}]";
    }

    /// <summary>取本机首个可用 IPv4 地址（用于心跳上报，作为兜底，真实 IP 由服务端从 UDP 包获取）。</summary>
    public static string GetLocalIp()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up
                            && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Where(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                .Select(a => a.Address.ToString())
                .FirstOrDefault() ?? "";
        }
        catch { return ""; }
    }
}
