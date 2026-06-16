using System.Collections.Concurrent;
using CommunityToolkit.Mvvm.Messaging;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Events;
using PerAppTuner.Core.Models;
using Serilog;

namespace PerAppTuner.Core.Services;

/// <summary>
/// 规则引擎：进程事件订阅 → 规则匹配 → 激活去重 → 执行动作 → latest-wins 协调。
/// M2.1 完整实现。
/// </summary>
public sealed class RuleEngine : IRuleEngine, IDisposable
{
    private readonly IAudioController _audioController;
    private readonly IDisplayController _displayController;
    private readonly IConfigStore _configStore;
    private readonly IProcessMonitor _processMonitor;
    private readonly ConcurrentDictionary<Guid, Rule> _activeRules = new();
    private readonly ActivationStack _activationStack = new();

    // 300ms 稳定等待：进程启动后延迟触发，避免闪退误触发
    private const int StabilityDelayMs = 300;

    // 匹配缓存：已匹配过的进程名不再重复匹配（同进程多实例去重）
    private readonly ConcurrentDictionary<string, byte> _matchedProcesses = new(StringComparer.OrdinalIgnoreCase);

    private List<Rule> _rules = [];
    private CancellationTokenSource? _cts;

    public bool IsPaused { get; set; }

    public RuleEngine(
        IAudioController audioController,
        IDisplayController displayController,
        IConfigStore configStore,
        IProcessMonitor processMonitor)
    {
        _audioController = audioController;
        _displayController = displayController;
        _configStore = configStore;
        _processMonitor = processMonitor;
    }

    public void Start()
    {
        _ = StartAsync();
    }

    private async Task StartAsync()
    {
        try
        {
            _rules = await _configStore.LoadAsync<List<Rule>>("Rules") ?? [];
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Failed to load rules during engine start");
            _rules = [];
        }

        _cts = new CancellationTokenSource();
        _processMonitor.ProcessStarted += OnProcessStarted;
        _processMonitor.ProcessStopped += OnProcessStopped;
        _processMonitor.Start();
    }

    public void Stop()
    {
        _cts?.Cancel();
        _processMonitor.ProcessStarted -= OnProcessStarted;
        _processMonitor.ProcessStopped -= OnProcessStopped;
        _processMonitor.Stop();
        _activeRules.Clear();
        _activationStack.Clear();
        _matchedProcesses.Clear();
    }

    /// <summary>
    /// 进程启动回调：匹配规则 → 300ms 稳定 → 激活去重 → 执行。
    /// </summary>
    private async void OnProcessStarted(object? sender, ProcessEventArgs e)
    {
        if (IsPaused) return;

        try
        {
            // 查找匹配规则（大小写不敏感，enabled=true）
            var matched = _rules.FindAll(r =>
                r.Enabled &&
                string.Equals(r.Match.Value, e.ProcessName, StringComparison.OrdinalIgnoreCase));

            if (matched.Count == 0)
                return;

            // 300ms 稳定等待
            await Task.Delay(StabilityDelayMs, _cts?.Token ?? CancellationToken.None);

            foreach (var rule in matched)
            {
                await ActivateRuleAsync(rule, e.ProcessName);
            }
        }
        catch (OperationCanceledException)
        {
            // 引擎已停止
        }
        catch (Exception)
        {
            // 单次匹配失败不影响其他规则
        }
    }

    /// <summary>
    /// 进程退出回调。匹配规则 → 弹出激活栈 → latest-wins 决定是否还原。
    /// </summary>
    private async void OnProcessStopped(object? sender, ProcessEventArgs e)
    {
        if (IsPaused) return;

        try
        {
            // 查找此进程可能关联的规则（已在激活栈中）
            var deactivated = _rules.FindAll(r =>
                _activeRules.ContainsKey(r.Id) &&
                string.Equals(r.Match.Value, e.ProcessName, StringComparison.OrdinalIgnoreCase));

            foreach (var rule in deactivated)
            {
                _activeRules.TryRemove(rule.Id, out _);
                var (entry, shouldRestore) = _activationStack.Pop(rule.Id);

                if (shouldRestore && entry != null)
                {
                    // 栈空：还原到最初状态
                    await RestoreStateAsync(entry);
                }
                // latest-wins: 栈非空 → 跳过还原，保持当前值

                WeakReferenceMessenger.Default.Send(new RuleDeactivatedEvent
                {
                    Rule = rule,
                    ProcessName = e.ProcessName,
                    DidRestore = shouldRestore
                });
            }
        }
        catch (Exception)
        {
            // 单次退出处理失败不影响其他
        }
    }

    /// <summary>
    /// 激活单条规则：去重 → 快照当前状态 → 压栈 → 执行动作 → 发送事件。
    /// </summary>
    private async Task ActivateRuleAsync(Rule rule, string processName)
    {
        if (_activeRules.ContainsKey(rule.Id))
            return;

        _activeRules[rule.Id] = rule;

        try
        {
            // 快照当前状态（用于退出还原）
            var prevAudio = await _audioController.GetDefaultDeviceIdAsync();
            var prevBrightness = await SnapshotBrightnessAsync();

            // 压入激活栈
            _activationStack.Push(rule, prevAudio, prevBrightness);

            // 执行规则动作
            await ExecuteRuleActionsAsync(rule);
            _matchedProcesses[processName] = 1;

            WeakReferenceMessenger.Default.Send(new RuleActivatedEvent
            {
                Rule = rule,
                ProcessName = processName
            });
        }
        catch
        {
            _activeRules.TryRemove(rule.Id, out _);
            _activationStack.Pop(rule.Id); // 清理失败的栈条目
        }
    }

    /// <summary>
    /// 执行规则的 on_start 动作（音频 + 亮度）。
    /// </summary>
    private async Task ExecuteRuleActionsAsync(Rule rule)
    {
        // 冷却检查
        if (rule.CooldownMs > 0)
        {
            await Task.Delay(rule.CooldownMs);
        }

        // 音频切换
        var audio = rule.OnStart.Audio;
        if (audio?.DeviceId != null)
        {
            var skip = audio.SkipIfSame;
            if (skip)
            {
                var currentId = await _audioController.GetDefaultDeviceIdAsync();
                if (string.Equals(currentId, audio.DeviceId, StringComparison.OrdinalIgnoreCase))
                    skip = true; // 已是目标设备，跳过
                else
                    skip = false;
            }

            if (!skip)
            {
                await _audioController.SetDefaultDeviceAsync(audio.DeviceId);
            }
        }

        // 亮度调节
        var brightness = rule.OnStart.Brightness;
        if (brightness?.Percent >= 0)
        {
            var monitors = await _displayController.GetMonitorsAsync();
            foreach (var m in monitors)
            {
                if (brightness.MonitorIndex < 0 || m.MonitorIndex == brightness.MonitorIndex)
                {
                    await _displayController.SetBrightnessAsync(m.Id, brightness.Percent);
                }
            }
        }
    }

    public async Task<bool> ManualTriggerAsync(Rule rule, CancellationToken ct = default)
    {
        if (!rule.Enabled || IsPaused)
            return false;

        if (_activeRules.ContainsKey(rule.Id))
            return false;

        _activeRules[rule.Id] = rule;
        try
        {
            await ExecuteRuleActionsAsync(rule);
            return true;
        }
        catch
        {
            _activeRules.TryRemove(rule.Id, out _);
            return false;
        }
    }

    public async Task RestoreDefaultsAsync(CancellationToken ct = default)
    {
        await _audioController.RestoreDefaultAsync(ct);
        await _displayController.RestoreDefaultAsync(ct);
    }

    public IReadOnlyList<Rule> GetActiveRules() => _activeRules.Values.ToList();

    /// <summary>
    /// 快照所有显示器当前亮度。
    /// </summary>
    private async Task<Dictionary<string, int>> SnapshotBrightnessAsync()
    {
        var result = new Dictionary<string, int>();
        try
        {
            var monitors = await _displayController.GetMonitorsAsync();
            foreach (var m in monitors)
            {
                var b = await _displayController.GetBrightnessAsync(m.Id);
                if (b >= 0)
                    result[m.Id] = b;
            }
        }
        catch { }
        return result;
    }

    /// <summary>
    /// 还原到激活栈条目中记录的前序状态。
    /// </summary>
    private async Task RestoreStateAsync(ActivationEntry entry)
    {
        if (entry.PreviousAudioDeviceId != null)
        {
            await _audioController.SetDefaultDeviceAsync(entry.PreviousAudioDeviceId);
        }

        foreach (var (monitorId, brightness) in entry.PreviousBrightness)
        {
            await _displayController.SetBrightnessAsync(monitorId, brightness);
        }
    }

    public void Dispose()
    {
        Stop();
        _cts?.Dispose();
    }
}
