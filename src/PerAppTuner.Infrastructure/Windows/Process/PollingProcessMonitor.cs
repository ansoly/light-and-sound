using System.Diagnostics;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Models;

namespace PerAppTuner.Infrastructure.Windows.Process;

/// <summary>
/// 轮询式进程监测（WMI 不可用时的降级方案）。
/// AD-04: 1500ms 间隔 Process.GetProcessesByName diff。
/// </summary>
public sealed class PollingProcessMonitor : IProcessMonitor, IDisposable
{
    private const int PollIntervalMs = 1500;

    private System.Threading.Timer? _timer;
    private readonly SynchronizationContext? _syncContext;
    private HashSet<string> _previousProcesses = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _processCount = new(StringComparer.OrdinalIgnoreCase);
    private bool _isRunning;

    public event EventHandler<ProcessEventArgs>? ProcessStarted;
    public event EventHandler<ProcessEventArgs>? ProcessStopped;
    public bool IsMonitoring { get; private set; }

    public PollingProcessMonitor()
    {
        _syncContext = SynchronizationContext.Current;
    }

    public void Start()
    {
        if (IsMonitoring)
            return;

        _previousProcesses = GetCurrentProcessNames();
        _timer = new System.Threading.Timer(OnPoll, null, PollIntervalMs, PollIntervalMs);
        IsMonitoring = true;
        _isRunning = true;
    }

    public void Stop()
    {
        IsMonitoring = false;
        _isRunning = false;
        _timer?.Dispose();
        _timer = null;
        _processCount.Clear();
    }

    private void OnPoll(object? state)
    {
        if (!_isRunning)
            return;

        try
        {
            var currentProcesses = GetCurrentProcessNames();

            // 新启动的进程
            var started = currentProcesses
                .Except(_previousProcesses, StringComparer.OrdinalIgnoreCase)
                .ToList();

            // 已退出的进程
            var stopped = _previousProcesses
                .Except(currentProcesses, StringComparer.OrdinalIgnoreCase)
                .ToList();

            _previousProcesses = currentProcesses;

            lock (_processCount)
            {
                foreach (var name in started)
                {
                    _processCount.TryGetValue(name, out var count);
                    if (count == 0)
                    {
                        RaiseProcessStarted(name);
                    }
                    _processCount[name] = count + 1;
                }

                foreach (var name in stopped)
                {
                    _processCount.Remove(name, out _);
                    RaiseProcessStopped(name);
                }
            }
        }
        catch
        {
            // 轮询异常不影响下一轮
        }
    }

    private static HashSet<string> GetCurrentProcessNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var proc in System.Diagnostics.Process.GetProcesses())
            {
                try
                {
                    var name = proc.ProcessName;
                    if (!string.IsNullOrEmpty(name))
                        names.Add($"{name}.exe");
                }
                catch
                {
                    // 跳过无法访问的进程
                }
            }
        }
        catch
        {
            // 枚举失败返回空集合
        }
        return names;
    }

    private void RaiseProcessStarted(string name)
    {
        var args = new ProcessEventArgs { ProcessName = name, ProcessId = -1 };

        if (_syncContext != null)
            _syncContext.Post(_ => ProcessStarted?.Invoke(this, args), null);
        else
            ProcessStarted?.Invoke(this, args);
    }

    private void RaiseProcessStopped(string name)
    {
        var args = new ProcessEventArgs { ProcessName = name, ProcessId = -1 };

        if (_syncContext != null)
            _syncContext.Post(_ => ProcessStopped?.Invoke(this, args), null);
        else
            ProcessStopped?.Invoke(this, args);
    }

    public void Dispose()
    {
        Stop();
    }
}
