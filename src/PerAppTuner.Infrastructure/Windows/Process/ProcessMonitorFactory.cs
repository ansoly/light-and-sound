using PerAppTuner.Core.Abstractions;
using Serilog;

namespace PerAppTuner.Infrastructure.Windows.Process;

/// <summary>
/// 进程监测工厂。启动时探测 WMI 可用性，失败则自动降级到轮询模式。
/// AD-04: 启动探测 WMI（2s 超时）→ 失败即进入轮询模式。
/// </summary>
public static class ProcessMonitorFactory
{
    /// <summary>
    /// 创建合适的 IProcessMonitor 实现。
    /// </summary>
    /// <returns>
    /// (monitor, isWmi) — isWmi=true 表示使用 WMI，false 表示降级到轮询。
    /// </returns>
    public static (IProcessMonitor Monitor, bool IsWmi) Create()
    {
        if (WmiProcessMonitor.IsWmiAvailable())
        {
            Log.Information("WMI is available, using WMI process monitor");
            return (new WmiProcessMonitor(), true);
        }

        Log.Warning("WMI is NOT available (timeout or disabled), falling back to polling monitor (1500ms)");
        return (new PollingProcessMonitor(), false);
    }
}
