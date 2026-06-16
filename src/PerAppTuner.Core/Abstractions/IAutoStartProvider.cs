namespace PerAppTuner.Core.Abstractions;

/// <summary>
/// 开机自启抽象。AD-06: 主方案 Task Scheduler，降级 HKCU Run 键。
/// </summary>
public interface IAutoStartProvider
{
    /// <summary>当前是否启用自启。</summary>
    Task<bool> IsEnabledAsync(CancellationToken ct = default);

    /// <summary>启用自启。优先 Task Scheduler，失败降级 Run 键。</summary>
    Task<bool> EnableAsync(CancellationToken ct = default);

    /// <summary>禁用自启。清理所有路径。</summary>
    Task<bool> DisableAsync(CancellationToken ct = default);
}
