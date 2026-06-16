using PerAppTuner.Core.Models;

namespace PerAppTuner.Core.Services;

/// <summary>
/// 规则激活栈。维护规则的进入顺序和原始状态，实现 latest-wins 还原策略。
///
/// 语义（D2 决策）:
/// - A 启动 → 记录原始值 → 应用 A 值 → 压栈 A
/// - B 启动 → 记录原始值（当前已是 A 值）→ 应用 B 值 → 压栈 B
/// - B 退出 → 弹出 B → 栈顶是 A → A 未退出（仍激活中），不还原，保持 B 值
/// - A 退出 → 弹出 A → 栈空 → 还原到 A 进入前的原始值
/// </summary>
public sealed class ActivationStack
{
    private readonly Stack<ActivationEntry> _stack = new();

    /// <summary>
    /// 栈中规则数。
    /// </summary>
    public int Count => _stack.Count;

    /// <summary>
    /// 当前栈顶条目（最后激活的规则）。
    /// </summary>
    public ActivationEntry? Top => _stack.Count > 0 ? _stack.Peek() : null;

    /// <summary>
    /// 规则激活时调用：记录当前系统状态为"进入前原始值"，压栈。
    /// </summary>
    /// <param name="rule">激活的规则</param>
    /// <param name="previousAudioDeviceId">进入前音频设备 ID</param>
    /// <param name="previousBrightness">进入前亮度 (monitorId → 0-100)</param>
    public void Push(
        Rule rule,
        string? previousAudioDeviceId,
        Dictionary<string, int> previousBrightness)
    {
        _stack.Push(new ActivationEntry
        {
            RuleId = rule.Id,
            RuleName = rule.Name,
            PreviousAudioDeviceId = previousAudioDeviceId,
            PreviousBrightness = new Dictionary<string, int>(previousBrightness),
            PushedAt = DateTime.UtcNow
        });
    }

    /// <summary>
    /// 规则退出时调用：弹出栈顶，返回该规则的原始状态。
    /// 如果弹出后栈非空，说明还有其他规则激活中——调用者应跳过还原（latest-wins）。
    /// </summary>
    /// <returns>弹出的条目，以及是否应该还原（栈空 = true）。</returns>
    public (ActivationEntry? Entry, bool ShouldRestore) Pop(Guid ruleId)
    {
        // 遍历找到对应条目（可能在栈中非栈顶位置，如 B 先退出的情况）
        if (_stack.Count == 0)
            return (null, false);

        // standard case: 后进先出
        if (_stack.Peek().RuleId == ruleId)
        {
            var entry = _stack.Pop();
            var shouldRestore = _stack.Count == 0;
            return (entry, shouldRestore);
        }

        // 非栈顶退出（如 A 先于 B 退出）：重建栈
        var entries = _stack.ToArray();
        _stack.Clear();

        ActivationEntry? removed = null;
        foreach (var e in entries.Reverse())
        {
            if (e.RuleId == ruleId && removed == null)
            {
                removed = e;
                continue; // 不重新压入
            }
            _stack.Push(e);
        }

        return (removed, _stack.Count == 0);
    }

    /// <summary>
    /// 获取栈中所有活跃规则 ID。
    /// </summary>
    public IReadOnlyList<Guid> GetActiveRuleIds() => _stack.Select(e => e.RuleId).ToList();

    /// <summary>
    /// 清空栈（引擎停止时）。
    /// </summary>
    public void Clear() => _stack.Clear();
}

/// <summary>
/// 激活栈条目：记录规则进入前的系统状态，用于退出还原。
/// </summary>
public sealed class ActivationEntry
{
    /// <summary>规则 ID。</summary>
    public Guid RuleId { get; init; }

    /// <summary>规则名称（调试用）。</summary>
    public string RuleName { get; init; } = string.Empty;

    /// <summary>进入前音频默认设备 ID。</summary>
    public string? PreviousAudioDeviceId { get; init; }

    /// <summary>进入前所有显示器亮度 (monitorId → 0-100)。</summary>
    public Dictionary<string, int> PreviousBrightness { get; init; } = [];

    /// <summary>压栈时间。</summary>
    public DateTime PushedAt { get; init; }
}
