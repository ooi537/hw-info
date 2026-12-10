using System.Text;

namespace HwInfoCS.Shared;

/// <summary>硬件信息导出为 CSV（字段全部加引号，写文件时用带 BOM 的 UTF-8，Excel 可直接打开）。</summary>
public static class HwInfoCsv
{
    public static string Build(IEnumerable<HwInfo> datas)
    {
        var props = typeof(HwInfo).GetProperties();
        var sb = new StringBuilder();

        // 表头
        sb.AppendLine(string.Join(",", props.Select(p => Quote(HwInfoText.DisplayName(p)))));

        // 数据行
        foreach (var d in datas)
            sb.AppendLine(string.Join(",", props.Select(p => Quote(p.GetValue(d)?.ToString() ?? ""))));

        return sb.ToString();
    }

    private static string Quote(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
}
