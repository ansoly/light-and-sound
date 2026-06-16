using PerAppTuner.Core.Models;

namespace PerAppTuner.Core.Abstractions;

/// <summary>
/// 规则引擎抽象。负责规则匹配、激活去重、latest-wins 协调。
/// </summary>
public interface IRuleEngine
{
    /// <summary>
    /// 启动引擎（订阅 IProcessMonitor）。
    /// </summary>
    void Start();

    /// <summary>
    /// 停止引擎（取消订阅、清空激活栈）。
    /// </summary>
    void Stop();

    /// <summary>
    /// 手动触发一条规则的启动动作（用于测试/调试）。
    /// </summary>
    Task<bool> ManualTriggerAsync(Rule rule, CancellationToken ct = default);

    /// <summary>
    /// 暂停/恢复所有规则。
    /// </summary>
    bool IsPaused { get; set; }

    /// <summary>
    /// 一键还原默认音频设备和亮度。
    /// </summary>
    Task RestoreDefaultsAsync(CancellationToken ct = default);

    /// <summary>
    /// 当前激活的规则列表（供 UI 显示）。
    /// </summary>
    IReadOnlyList<Rule> GetActiveRules();
}
