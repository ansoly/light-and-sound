using System.Text.Json.Serialization;

namespace PerAppTuner.Core.Models;

/// <summary>
/// 自动化规则。PRD F4 schema 完整映射。
/// </summary>
public sealed class Rule
{
    /// <summary>规则唯一标识。</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>规则显示名称。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>是否启用。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>应用匹配条件。</summary>
    public MatchCondition Match { get; set; } = new();

    /// <summary>应用启动时执行的动作。</summary>
    public RuleAction OnStart { get; set; } = new();

    /// <summary>应用退出时执行的动作。</summary>
    public RuleAction OnExit { get; set; } = new();

    /// <summary>触发冷却时间 (ms)，防止频繁切换。</summary>
    public int CooldownMs { get; set; } = 1500;

    /// <summary>创建时间。</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// 匹配条件——按进程名匹配。
/// </summary>
public sealed class MatchCondition
{
    /// <summary>匹配类型。</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public MatchType Type { get; set; } = MatchType.ProcessName;

    /// <summary>匹配值（如 "chrome.exe"，大小写不敏感）。</summary>
    public string Value { get; set; } = string.Empty;
}

public enum MatchType
{
    ProcessName
}

/// <summary>
/// 规则动作——启动/退出时的音频与亮度操作。
/// </summary>
public sealed class RuleAction
{
    /// <summary>音频操作。</summary>
    public AudioAction? Audio { get; set; }

    /// <summary>亮度操作。</summary>
    public BrightnessAction? Brightness { get; set; }
}

/// <summary>
/// 音频规则动作。
/// </summary>
public sealed class AudioAction
{
    /// <summary>目标设备 ID（null 表示不切换）。</summary>
    public string? DeviceId { get; set; }

    /// <summary>如果已经是目标设备则跳过。</summary>
    public bool SkipIfSame { get; set; } = true;

    /// <summary>是否还原到进入前设备（用于 OnExit）。</summary>
    public bool Restore { get; set; }
}

/// <summary>
/// 亮度规则动作。
/// </summary>
public sealed class BrightnessAction
{
    /// <summary>目标亮度百分比 (0-100)。-1 表示不设置。</summary>
    public int Percent { get; set; } = -1;

    /// <summary>目标显示器索引（all = -1, 0..N 为具体显示器）。</summary>
    public int MonitorIndex { get; set; } = -1;

    /// <summary>是否还原到进入前亮度（用于 OnExit）。</summary>
    public bool Restore { get; set; }
}
