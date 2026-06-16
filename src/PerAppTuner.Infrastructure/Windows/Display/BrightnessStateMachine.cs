using System.Collections.Concurrent;
using PerAppTuner.Core.Models;

namespace PerAppTuner.Infrastructure.Windows.Display;

/// <summary>
/// 调光三级降级状态机。
/// 职责：重试（3 次 × 150ms）、节流（200ms）、降级模式持久化、冷启动优先 DDC。
/// 每个显示器独立维护状态。
/// </summary>
public sealed class BrightnessStateMachine
{
    private readonly DdcDisplayController _ddc;
    private readonly GammaDisplayController _gamma;

    private readonly ConcurrentDictionary<string, MonitorState> _states = new();
    private readonly ConcurrentDictionary<string, DateTime> _lastSetTime = new();

    private const int MaxRetries = 3;
    private const int RetryIntervalMs = 150;
    private const int ThrottleMs = 200;

    public BrightnessStateMachine(DdcDisplayController ddc, GammaDisplayController gamma)
    {
        _ddc = ddc;
        _gamma = gamma;
    }

    /// <summary>
    /// 执行亮度设置，走三级降级 + 重试 + 节流。
    /// 返回最终使用的模式。
    /// </summary>
    public async Task<(bool Success, BrightnessMode Mode)> SetBrightnessAsync(
        string monitorId, int brightness, CancellationToken ct = default)
    {
        var clamped = Math.Clamp(brightness, 0, 100);

        // 节流：200ms 内重复设置跳过
        if (!ShouldProcess(monitorId))
            return (true, GetCurrentMode(monitorId));

        var state = _states.GetOrAdd(monitorId, _ => new MonitorState());
        var mode = state.CurrentMode;

        // 尝试 DDC HighLevel
        if (mode <= BrightnessMode.DdcHighLevel)
        {
            var result = await TryWithRetry(
                () => _ddc.SetBrightnessHighLevel(monitorId, clamped),
                $"DDC HighLevel [{monitorId}]", ct);

            if (result)
            {
                state.OnSuccess(BrightnessMode.DdcHighLevel);
                RecordSetTime(monitorId);
                return (true, BrightnessMode.DdcHighLevel);
            }

            state.OnFail(BrightnessMode.DdcHighLevel);
        }

        // 降级 DDC LowLevel
        if (state.CurrentMode <= BrightnessMode.DdcLowLevel)
        {
            var result = await TryWithRetry(
                () => _ddc.SetBrightnessLowLevel(monitorId, clamped),
                $"DDC LowLevel [{monitorId}]", ct);

            if (result)
            {
                state.OnSuccess(BrightnessMode.DdcLowLevel);
                RecordSetTime(monitorId);
                return (true, BrightnessMode.DdcLowLevel);
            }

            state.OnFail(BrightnessMode.DdcLowLevel);
        }

        // 最终降级 Gamma
        state.CurrentMode = BrightnessMode.Gamma;
        var gammaResult = _gamma.SetBrightness(monitorId, clamped);
        RecordSetTime(monitorId);
        return (gammaResult, BrightnessMode.Gamma);
    }

    /// <summary>
    /// 获取当前显示器降级模式。
    /// </summary>
    public BrightnessMode GetCurrentMode(string monitorId)
    {
        return _states.TryGetValue(monitorId, out var state)
            ? state.CurrentMode
            : BrightnessMode.DdcHighLevel;
    }

    /// <summary>
    /// 重置指定显示器的降级状态（热插拔/唤醒后从 DDC 重新开始）。
    /// </summary>
    public void Reset(string monitorId)
    {
        _states.TryRemove(monitorId, out _);
    }

    /// <summary>
    /// 重置所有显示器状态。
    /// </summary>
    public void ResetAll()
    {
        _states.Clear();
        _lastSetTime.Clear();
    }

    /// <summary>
    /// 带重试的操作执行器。AD-03: 最大 3 次，间隔 150ms。
    /// </summary>
    private async Task<bool> TryWithRetry(
        Func<bool> operation, string description, CancellationToken ct)
    {
        for (int i = 0; i < MaxRetries; i++)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                if (operation())
                    return true;
            }
            catch
            {
                // 单次尝试失败，等间隔后重试
            }

            if (i < MaxRetries - 1)
            {
                await Task.Delay(RetryIntervalMs, ct);
            }
        }

        return false;
    }

    /// <summary>
    /// 节流检查：200ms 内同一显示器的设置请求跳过。
    /// </summary>
    private bool ShouldProcess(string monitorId)
    {
        if (_lastSetTime.TryGetValue(monitorId, out var lastTime))
        {
            if ((DateTime.UtcNow - lastTime).TotalMilliseconds < ThrottleMs)
                return false;
        }
        return true;
    }

    private void RecordSetTime(string monitorId)
    {
        _lastSetTime[monitorId] = DateTime.UtcNow;
    }

    /// <summary>
    /// 单个显示器的降级状态。
    /// </summary>
    private sealed class MonitorState
    {
        public BrightnessMode CurrentMode { get; set; } = BrightnessMode.DdcHighLevel;
        private int _consecutiveFailures;

        /// <summary>
        /// 累计失败次数达到阈值后降级。
        /// </summary>
        public void OnFail(BrightnessMode attemptedMode)
        {
            _consecutiveFailures++;

            if (_consecutiveFailures >= 3)
            {
                // 连续失败 3 次执行降级
                CurrentMode = attemptedMode switch
                {
                    BrightnessMode.DdcHighLevel => BrightnessMode.DdcLowLevel,
                    BrightnessMode.DdcLowLevel => BrightnessMode.Gamma,
                    _ => BrightnessMode.Gamma
                };
                _consecutiveFailures = 0;
            }
        }

        /// <summary>
        /// 成功一次即重置该模式的失败计数（但模式不变——下次冷启动才重试上一级）。
        /// </summary>
        public void OnSuccess(BrightnessMode mode)
        {
            _consecutiveFailures = 0;
        }
    }
}
