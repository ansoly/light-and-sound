using System.Text.Json.Serialization;

namespace PerAppTuner.Core.Models;

/// <summary>
/// 快捷键修饰键标志。
/// </summary>
[Flags]
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum KeyModifiers
{
    None = 0,
    Ctrl = 1,
    Alt = 2,
    Shift = 4,
    Win = 8
}

/// <summary>
/// 快捷键绑定模型。PRD F9 default_bindings 映射。
/// </summary>
public sealed class HotkeyBinding
{
    /// <summary>操作标识（如 "toggle_audio_panel"）。</summary>
    public string ActionId { get; set; } = string.Empty;

    /// <summary>修饰键组合。</summary>
    public KeyModifiers Modifiers { get; set; } = KeyModifiers.Ctrl | KeyModifiers.Alt;

    /// <summary>主键（System.Windows.Forms.Keys 枚举值）。</summary>
    public int Key { get; set; }

    /// <summary>是否为出厂默认绑定。</summary>
    public bool IsDefault { get; set; }

    /// <summary>获取修饰键部分的显示文本。</summary>
    public string ModifierText()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(KeyModifiers.Ctrl)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(KeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(KeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(KeyModifiers.Win)) parts.Add("Win");
        return string.Join("+", parts);
    }
}
