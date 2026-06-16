using PerAppTuner.Core.Models;

namespace PerAppTuner.Core.Events;

/// <summary>
/// 规则激活事件。当进程启动匹配到规则时发出。
/// </summary>
public sealed class RuleActivatedEvent
{
    /// <summary>匹配到的规则。</summary>
    public Rule Rule { get; init; } = null!;

    /// <summary>触发该规则的进程名。</summary>
    public string ProcessName { get; init; } = string.Empty;

    /// <summary>触发时间。</summary>
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;
}
