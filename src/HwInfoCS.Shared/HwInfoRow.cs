namespace HwInfoCS.Shared;

/// <summary>硬件信息明细行（项目名 / 值），供界面列表绑定。</summary>
public sealed class HwInfoRow
{
    public HwInfoRow(string key, string value)
    {
        Key = key;
        Value = value;
    }

    public string Key { get; }
    public string Value { get; }
}
