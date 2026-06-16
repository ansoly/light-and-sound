using PerAppTuner.Core.Models;

namespace PerAppTuner.Core.Abstractions;

/// <summary>
/// 显示器亮度控制抽象。所有亮度操作（枚举、读取、设置、降级模式、保存/还原默认）
/// 均通过此接口，外部不依赖具体实现。
/// AD-03: 实现由 DdcDisplayController + GammaDisplayController + CompositeDisplayController 组合完成。
/// </summary>
public interface IDisplayController
{
    /// <summary>
    /// 获取所有外接显示器列表（含当前亮度和调光模式）。
    /// </summary>
    Task<IReadOnlyList<MonitorInfo>> GetMonitorsAsync(CancellationToken ct = default);

    /// <summary>
    /// 获取指定显示器的当前亮度 (0-100)。失败返回 -1。
    /// </summary>
    Task<int> GetBrightnessAsync(string monitorId, CancellationToken ct = default);

    /// <summary>
    /// 设置指定显示器的亮度 (0-100)。
    /// 内部走三级降级状态机：DdcHighLevel → DdcLowLevel → Gamma。
    /// </summary>
    Task<bool> SetBrightnessAsync(string monitorId, int brightness, CancellationToken ct = default);

    /// <summary>
    /// 获取指定显示器当前的调光模式。
    /// </summary>
    Task<BrightnessMode> GetCurrentModeAsync(string monitorId, CancellationToken ct = default);

    /// <summary>
    /// 保存当前所有显示器亮度为用户默认配置。
    /// </summary>
    Task SaveCurrentAsDefaultAsync(CancellationToken ct = default);

    /// <summary>
    /// 还原所有显示器到用户保存的默认亮度。
    /// </summary>
    Task RestoreDefaultAsync(CancellationToken ct = default);

    /// <summary>
    /// 力重置降级缓存。下次调光从 DdcHighLevel 重新尝试（热插拔/唤醒后调用）。
    /// </summary>
    void ResetDegradationState(string monitorId);

    /// <summary>
    /// 重置所有显示器的降级缓存（热插拔/唤醒后调用）。
    /// </summary>
    void ResetAllDegradationStates();
}
