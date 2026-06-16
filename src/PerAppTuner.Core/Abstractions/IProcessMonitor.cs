using PerAppTuner.Core.Models;

namespace PerAppTuner.Core.Abstractions;

/// <summary>
/// 进程监测抽象。统一进程启动/退出事件来源。
/// AD-04: 主实现 = WMI ManagementEventWatcher，降级 = 1500ms 轮询。
/// 事件回调必须在主线程触发（通过 SynchronizationContext.Post）。
/// </summary>
public interface IProcessMonitor
{
    /// <summary>
    /// 进程启动事件。同进程名多实例只触发一次（AD-04 去重）。
    /// </summary>
    event EventHandler<ProcessEventArgs>? ProcessStarted;

    /// <summary>
    /// 进程退出事件。仅当该进程名的最后一个实例退出时触发。
    /// </summary>
    event EventHandler<ProcessEventArgs>? ProcessStopped;

    /// <summary>
    /// 启动监测。幂等——重复调用不报错。
    /// </summary>
    void Start();

    /// <summary>
    /// 停止监测。释放 WMI 订阅或轮询定时器。
    /// </summary>
    void Stop();

    /// <summary>
    /// 当前是否处于活跃监测状态。
    /// </summary>
    bool IsMonitoring { get; }
}
