using System.Management;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Models;

namespace PerAppTuner.Infrastructure.Windows.Process;

/// <summary>
/// 基于 WMI ManagementEventWatcher 的进程监测。
/// 订阅 Win32_ProcessStartTrace / Win32_ProcessStopTrace 事件，< 500ms 延迟。
/// AD-04: 回调通过 SynchronizationContext.Post 回到主线程。
/// </summary>
public sealed class WmiProcessMonitor : IProcessMonitor, IDisposable
{
    private ManagementEventWatcher? _startWatcher;
    private ManagementEventWatcher? _stopWatcher;
    private readonly SynchronizationContext? _syncContext;
    private int _activeCount;

    // 同进程名多实例计数（去重：仅首次启动/末次退出触发事件）
    private readonly Dictionary<string, int> _processCount = new(StringComparer.OrdinalIgnoreCase);

    public event EventHandler<ProcessEventArgs>? ProcessStarted;
    public event EventHandler<ProcessEventArgs>? ProcessStopped;
    public bool IsMonitoring { get; private set; }

    /// <summary>
    /// 探测当前环境 WMI 是否可用。
    /// </summary>
    public static bool IsWmiAvailable()
    {
        try
        {
            using var scope = new ManagementScope(@"\\.\root\CIMV2");
            scope.Options.Timeout = TimeSpan.FromSeconds(2);
            scope.Connect();
            return scope.IsConnected;
        }
        catch
        {
            return false;
        }
    }

    public WmiProcessMonitor()
    {
        _syncContext = SynchronizationContext.Current;
    }

    public void Start()
    {
        if (IsMonitoring)
            return;

        try
        {
            var startQuery = new WqlEventQuery(
                "SELECT * FROM Win32_ProcessStartTrace");

            _startWatcher = new ManagementEventWatcher(startQuery);
            _startWatcher.EventArrived += OnProcessStarted;
            _startWatcher.Start();

            var stopQuery = new WqlEventQuery(
                "SELECT * FROM Win32_ProcessStopTrace");

            _stopWatcher = new ManagementEventWatcher(stopQuery);
            _stopWatcher.EventArrived += OnProcessStopped;
            _stopWatcher.Start();

            IsMonitoring = true;
        }
        catch
        {
            // WMI 启动失败时清理
            Stop();
            throw;
        }
    }

    public void Stop()
    {
        IsMonitoring = false;

        _startWatcher?.Stop();
        _startWatcher?.Dispose();
        _startWatcher = null;

        _stopWatcher?.Stop();
        _stopWatcher?.Dispose();
        _stopWatcher = null;

        _processCount.Clear();
    }

    private void OnProcessStarted(object sender, EventArrivedEventArgs e)
    {
        try
        {
            var name = (string)e.NewEvent.Properties["ProcessName"].Value;
            var pid = Convert.ToInt32(e.NewEvent.Properties["ProcessID"].Value);

            if (string.IsNullOrEmpty(name))
                return;

            lock (_processCount)
            {
                _processCount.TryGetValue(name, out var count);

                // 仅首次实例触发事件（AD-04 去重）
                if (count == 0)
                {
                    RaiseProcessStarted(name, pid);
                }

                _processCount[name] = count + 1;
            }
        }
        catch
        {
            // 单次事件解析失败不影响后续
        }
    }

    private void OnProcessStopped(object sender, EventArrivedEventArgs e)
    {
        try
        {
            var name = (string)e.NewEvent.Properties["ProcessName"].Value;
            var pid = Convert.ToInt32(e.NewEvent.Properties["ProcessID"].Value);

            if (string.IsNullOrEmpty(name))
                return;

            lock (_processCount)
            {
                _processCount.TryGetValue(name, out var count);
                var newCount = Math.Max(0, count - 1);
                _processCount[name] = newCount;

                // 仅最后一个实例退出时触发事件
                if (newCount == 0)
                {
                    _processCount.Remove(name);
                    RaiseProcessStopped(name, pid);
                }
            }
        }
        catch
        {
            // 单次事件解析失败不影响后续
        }
    }

    /// <summary>
    /// AD-04: WMI 回调在 MTA 线程触发，必须 Marshal 回主线程。
    /// </summary>
    private void RaiseProcessStarted(string name, int pid)
    {
        var args = new ProcessEventArgs { ProcessName = name, ProcessId = pid };

        if (_syncContext != null)
        {
            _syncContext.Post(_ => ProcessStarted?.Invoke(this, args), null);
        }
        else
        {
            ProcessStarted?.Invoke(this, args);
        }
    }

    private void RaiseProcessStopped(string name, int pid)
    {
        var args = new ProcessEventArgs { ProcessName = name, ProcessId = pid };

        if (_syncContext != null)
        {
            _syncContext.Post(_ => ProcessStopped?.Invoke(this, args), null);
        }
        else
        {
            ProcessStopped?.Invoke(this, args);
        }
    }

    public void Dispose()
    {
        Stop();
    }
}
