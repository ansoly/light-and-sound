using NAudio.CoreAudioApi;
using PerAppTuner.Core.Abstractions;

namespace PerAppTuner.Infrastructure.Windows.Audio;

/// <summary>
/// 音频设备热插拔监听。通过 NAudio IMMNotificationClient 接收设备变更通知。
/// 当前默认设备被拔出时自动切换到下一个可用设备。
/// </summary>
public sealed class AudioDeviceNotifier : IDisposable
{
    private readonly MMDeviceEnumerator _enumerator = new();
    private readonly IAudioController _audioController;
    private Action<string, string>? _onDeviceRemoved; // (deviceName, newDeviceName)

    /// <summary>
    /// 设备变更回调：(deviceName, newDeviceName)。
    /// </summary>
    public event Action<string, string>? DeviceRemoved
    {
        add => _onDeviceRemoved += value;
        remove => _onDeviceRemoved -= value;
    }

    public AudioDeviceNotifier(IAudioController audioController)
    {
        _audioController = audioController;
    }

    /// <summary>
    /// 启动监听。
    /// </summary>
    public void Start()
    {
        _enumerator.RegisterEndpointNotificationCallback(new NotificationClient(this));
    }

    private async void OnDeviceStateChanged(string deviceId, bool removed)
    {
        if (!removed) return;

        try
        {
            // 获取被移除设备的名称
            var devices = await _audioController.GetDevicesAsync();
            var removedDevice = devices.FirstOrDefault(d => d.Id == deviceId);

            // 检查当前默认设备是否变化
            var currentDefaultId = await _audioController.GetDefaultDeviceIdAsync();
            if (string.IsNullOrEmpty(currentDefaultId) && devices.Count > 0)
            {
                // 默认设备被拔出，自动切到第一个可用设备
                var fallback = devices[0];
                await _audioController.SetDefaultDeviceAsync(fallback.Id);
                _onDeviceRemoved?.Invoke(
                    removedDevice?.Name ?? deviceId,
                    fallback.Name);
            }
        }
        catch
        {
            // 热插拔处理失败不影响
        }
    }

    public void Dispose()
    {
        _enumerator.Dispose();
    }

    private sealed class NotificationClient : NAudio.CoreAudioApi.Interfaces.IMMNotificationClient
    {
        private readonly AudioDeviceNotifier _parent;

        public NotificationClient(AudioDeviceNotifier parent) => _parent = parent;

        public void OnDeviceStateChanged(string deviceId, DeviceState newState)
        {
            if (newState == DeviceState.NotPresent || newState == DeviceState.Unplugged)
                _parent.OnDeviceStateChanged(deviceId, removed: true);
        }

        public void OnDeviceAdded(string pwstrDeviceId) { }
        public void OnDeviceRemoved(string deviceId) { }
        public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId) { }
        public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }
    }
}
