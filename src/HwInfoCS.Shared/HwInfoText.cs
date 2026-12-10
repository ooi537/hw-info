using System.ComponentModel;
using System.Reflection;
using System.Text;

namespace HwInfoCS.Shared;

/// <summary>把 <see cref="HwInfo"/> 转成界面展示所需的文本形式。</summary>
public static class HwInfoText
{
    private static readonly PropertyInfo[] Props = typeof(HwInfo).GetProperties();

    /// <summary>字段显示名（取 [DisplayName]，没有则用属性名）。</summary>
    public static string DisplayName(PropertyInfo p) =>
        p.GetCustomAttributes(typeof(DisplayNameAttribute), false)
         .Cast<DisplayNameAttribute>().FirstOrDefault()?.DisplayName ?? p.Name;

    /// <summary>明细行：多值字段（以 | 分隔）展开为多行。</summary>
    public static List<HwInfoRow> ToRows(HwInfo info)
    {
        var rows = new List<HwInfoRow>(Props.Length);
        foreach (var p in Props)
            rows.Add(new HwInfoRow(DisplayName(p), Expand(p.GetValue(info))));
        return rows;
    }

    /// <summary>纯文本预览（客户端"最近一次被采集"面板）。</summary>
    public static string ToPlainText(HwInfo info)
    {
        var sb = new StringBuilder();
        foreach (var p in Props)
        {
            var name = DisplayName(p);
            var val = p.GetValue(info);
            if (val is string s && s.Contains('|'))
            {
                sb.AppendLine($"{name}:");
                foreach (var item in s.Split('|', StringSplitOptions.RemoveEmptyEntries))
                    sb.AppendLine($"    - {item}");
            }
            else
            {
                sb.AppendLine($"{name}: {val}");
            }
        }
        return sb.ToString();
    }

    private static string Expand(object? v)
    {
        if (v is string s && s.Contains('|'))
            return string.Join("\n", s.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(x => "• " + x));
        return v?.ToString() ?? "";
    }
}
