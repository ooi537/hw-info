using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace HwInfoCS.Shared;

/// <summary>采集到的硬件信息数据模型（含资产登记字段）。</summary>
public class HwInfo
{
    [DisplayName("计算机名")]
    public string MachineName { get; set; } = "";

    [DisplayName("用户名")]
    public string UserName { get; set; } = "";

    [DisplayName("操作系统")]
    public string Os { get; set; } = "";

    [DisplayName("系统安装日期")]
    public string OsInstallDate { get; set; } = "";

    [DisplayName("主机型号")]
    public string Product { get; set; } = "";

    [DisplayName("序列号")]
    public string SerialNumber { get; set; } = "";

    [DisplayName("BIOS日期")]
    public string BiosDate { get; set; } = "";

    [DisplayName("BIOS版本")]
    public string BiosVersion { get; set; } = "";

    [DisplayName("CPU")]
    public string Cpu { get; set; } = "";

    [DisplayName("主板")]
    public string BaseBoard { get; set; } = "";

    [DisplayName("内存")]
    public string Memory { get; set; } = "";

    [DisplayName("硬盘")]
    public string Disk { get; set; } = "";

    [DisplayName("硬盘序列号")]
    public string DiskSN { get; set; } = "";

    [DisplayName("显卡")]
    public string Video { get; set; } = "";

    [DisplayName("显示器")]
    public string Monitor { get; set; } = "";

    [DisplayName("打印机")]
    public string Printer { get; set; } = "";

    [DisplayName("网卡")]
    public string NetworkAdapter { get; set; } = "";

    [DisplayName("IP地址")]
    public string Ip { get; set; } = "";

    [DisplayName("MAC地址")]
    public string Mac { get; set; } = "";

    [DisplayName("应用程序列表")]
    public string Apps { get; set; } = "";

    [DisplayName("姓名")]
    public string OwnerName { get; set; } = "";

    [DisplayName("位置")]
    public string Location { get; set; } = "";

    [DisplayName("备注")]
    public string Comment { get; set; } = "";

    [DisplayName("主机条码")]
    public string HostBarcode { get; set; } = "";

    [DisplayName("显示器条码")]
    public string MonitorBarcode { get; set; } = "";

    [DisplayName("采集时间")]
    public DateTime CollectTime { get; set; }
}
