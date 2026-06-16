using System.Collections.Concurrent;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Models;

namespace PerAppTuner.Infrastructure.Windows.Display;

/// <summary>
/// IDisplayController 组合实现。
/// 管理三级降级状态机：DdcHighLevel → DdcLowLevel → Gamma。
/// AD-03: 每个显示器独立维护降级状态。
/// </summary>
public sealed class CompositeDisplayController : IDisplayController
{
    private readonly DdcDisplayController _ddc;
    private readonly GammaDisplayController _gamma;
    private readonly BrightnessStateMachine _stateMachine;

    // 用户保存的默认亮度
    private readonly ConcurrentDictionary<string, int> _defaultBrightness = new();

    public CompositeDisplayController(
        DdcDisplayController ddc,
        GammaDisplayController gamma,
        BrightnessStateMachine stateMachine)
    {
        _ddc = ddc;
        _gamma = gamma;
        _stateMachine = stateMachine;
    }

    public Task<IReadOnlyList<MonitorInfo>> GetMonitorsAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var monitors = new List<MonitorInfo>();

        // 优先 DDC 枚举
        var ddcMonitors = _ddc.GetMonitors();
        foreach (var m in ddcMonitors)
        {
            var mode = _stateMachine.GetCurrentMode(m.Id);
            monitors.Add(m with { Mode = mode });
        }

        // Gamma 兜底：添加 DDC 未覆盖的屏幕
        var ddcIndices = new HashSet<int>(monitors.Select(m => m.MonitorIndex));
        var gammaMonitors = _gamma.GetMonitors();
        foreach (var m in gammaMonitors)
        {
            if (!ddcIndices.Contains(m.MonitorIndex) || monitors.Count == 0)
            {
                monitors.Add(m with { Mode = BrightnessMode.Gamma });
            }
        }

        return Task.FromResult<IReadOnlyList<MonitorInfo>>(monitors);
    }

    public Task<int> GetBrightnessAsync(string monitorId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (monitorId.StartsWith("ddc_"))
            return Task.FromResult(_ddc.GetBrightness(monitorId));

        // Gamma 模式无法精确读取，返回缓存值
        return Task.FromResult(-1);
    }

    public async Task<bool> SetBrightnessAsync(string monitorId, int brightness, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var (success, _) = await _stateMachine.SetBrightnessAsync(monitorId, brightness, ct);
        return success;
    }

    public Task<BrightnessMode> GetCurrentModeAsync(string monitorId, CancellationToken ct = default)
    {
        return Task.FromResult(_stateMachine.GetCurrentMode(monitorId));
    }

    public async Task SaveCurrentAsDefaultAsync(CancellationToken ct = default)
    {
        var monitors = await GetMonitorsAsync(ct);
        _defaultBrightness.Clear();

        foreach (var m in monitors)
        {
            if (m.CurrentBrightness >= 0)
                _defaultBrightness[m.Id] = m.CurrentBrightness;
        }
    }

    public async Task RestoreDefaultAsync(CancellationToken ct = default)
    {
        foreach (var (monitorId, brightness) in _defaultBrightness)
        {
            await SetBrightnessAsync(monitorId, brightness, ct);
        }
    }

    /// <summary>
    /// 重置降级缓存，下次调光从 DdcHighLevel 重新尝试。
    /// 热插拔/唤醒后调用。
    /// </summary>
    public void ResetDegradationState(string monitorId)
    {
        _stateMachine.Reset(monitorId);
    }

    public void ResetAllDegradationStates()
    {
        _stateMachine.ResetAll();
    }
}
