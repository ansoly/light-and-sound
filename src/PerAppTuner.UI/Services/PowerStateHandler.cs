using Microsoft.Win32;
using PerAppTuner.Core.Abstractions;
using Serilog;

namespace PerAppTuner.UI.Services;

/// <summary>
/// 休眠/睡眠唤醒自愈。监听 SystemEvents.PowerModeChanged，
/// Resume 时重新枚举设备并刷新。
/// </summary>
public sealed class PowerStateHandler : IDisposable
{
    private readonly IDisplayController _displayController;
    private readonly IAudioController _audioController;

    public PowerStateHandler(
        IDisplayController displayController,
        IAudioController audioController)
    {
        _displayController = displayController;
        _audioController = audioController;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    private async void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode != PowerModes.Resume)
            return;

        try
        {
            Log.Information("System resumed from sleep, reinitializing...");

            // 重置所有显示器降级缓存（休眠后 handle 可能失效）
            var monitors = await _displayController.GetMonitorsAsync();
            foreach (var m in monitors)
            {
                _displayController.ResetDegradationState(m.Id);
            }

            // 重新枚举音频设备
            await _audioController.GetDevicesAsync();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error during resume reinitialization");
        }
    }

    public void Dispose()
    {
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
    }
}
