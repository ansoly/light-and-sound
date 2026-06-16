using PerAppTuner.Core.Models;

namespace PerAppTuner.Core.Events;

/// <summary>
/// 规则停用事件。当进程退出且栈空（最后一个活跃规则退出）时发出。
/// </summary>
public sealed class RuleDeactivatedEvent
{
    /// <summary>停用的规则。</summary>
    public Rule Rule { get; init; } = null!;

    /// <summary>触发退出的进程名。</summary>
    public string ProcessName { get; init; } = string.Empty;

    /// <summary>是否执行了还原（栈空 = true，latest-wins 跳过 = false）。</summary>
    public bool DidRestore { get; init; }

    /// <summary>触发时间。</summary>
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;
}
