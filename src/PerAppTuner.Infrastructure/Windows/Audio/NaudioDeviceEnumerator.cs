using NAudio.CoreAudioApi;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Models;
using Microsoft.Win32;

namespace PerAppTuner.Infrastructure.Windows.Audio;

/// <summary>
/// 通过 NAudio MMDeviceEnumerator 枚举音频端点设备。
/// AD-02: 仅用于枚举和音量，禁止通过 NAudio 做 WASAPI 流操作。
/// </summary>
public sealed class NaudioDeviceEnumerator : IDisposable
{
    private readonly MMDeviceEnumerator _enumerator = new();

    /// <summary>
    /// 获取所有活动音频端点设备（输出 + 输入 + 通信）。
    /// </summary>
    public Task<IReadOnlyList<AudioDeviceInfo>> GetDevicesAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        var devices = new List<AudioDeviceInfo>();

        try
        {
            // 输出设备
            foreach (var device in _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                devices.Add(MapToInfo(device, AudioDeviceType.Output));
            }

            // 输入设备
            foreach (var device in _enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            {
                devices.Add(MapToInfo(device, AudioDeviceType.Input));
            }

            // 通信设备：查找标记为 Communications 的输出设备
            foreach (var device in _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                if (IsCommunicationDevice(device))
                {
                    // 已作为 Output 添加，更新标记
                    var existing = devices.FirstOrDefault(d => d.Id == device.ID);
                    if (existing != null)
                    {
                        // 保留 Output 条目，Communication 角色由 SetDefault 时区分
                    }
                }
            }
        }
        catch (Exception)
        {
            // 枚举失败时返回空列表，不抛异常
        }

        return Task.FromResult<IReadOnlyList<AudioDeviceInfo>>(devices);
    }

    /// <summary>
    /// 获取当前默认设备 ID。
    /// </summary>
    public string? GetDefaultDeviceId(AudioDeviceType role)
    {
        try
        {
            var dataFlow = role switch
            {
                AudioDeviceType.Input => DataFlow.Capture,
                _ => DataFlow.Render
            };

            var device = _enumerator.GetDefaultAudioEndpoint(dataFlow,
                role == AudioDeviceType.Communication ? Role.Communications : Role.Multimedia);

            return device?.ID;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 获取指定设备的音量 (0-100)。
    /// </summary>
    public int GetVolume(string deviceId)
    {
        try
        {
            var device = _enumerator.GetDevice(deviceId);
            return (int)Math.Round(device.AudioEndpointVolume.MasterVolumeLevelScalar * 100);
        }
        catch
        {
            return -1;
        }
    }

    /// <summary>
    /// 设置指定设备的音量 (0-100)。
    /// </summary>
    public void SetVolume(string deviceId, int volume)
    {
        var device = _enumerator.GetDevice(deviceId);
        device.AudioEndpointVolume.MasterVolumeLevelScalar = Math.Clamp(volume, 0, 100) / 100f;
    }

    /// <summary>
    /// 获取指定设备的静音状态。
    /// </summary>
    public bool IsMuted(string deviceId)
    {
        try
        {
            var device = _enumerator.GetDevice(deviceId);
            return device.AudioEndpointVolume.Mute;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 切换指定设备静音状态，返回新状态。
    /// </summary>
    public bool ToggleMute(string deviceId)
    {
        var device = _enumerator.GetDevice(deviceId);
        var newMute = !device.AudioEndpointVolume.Mute;
        device.AudioEndpointVolume.Mute = newMute;
        return newMute;
    }

    private static AudioDeviceInfo MapToInfo(MMDevice device, AudioDeviceType type)
    {
        return new AudioDeviceInfo
        {
            Id = device.ID,
            Name = device.FriendlyName,
            IconPath = GetDeviceIconPath(device.ID),
            Type = type,
            IsDefault = IsDeviceDefault(device),
            Volume = (int)Math.Round(device.AudioEndpointVolume.MasterVolumeLevelScalar * 100),
            IsMuted = device.AudioEndpointVolume.Mute
        };
    }

    private static bool IsDeviceDefault(MMDevice device)
    {
        try
        {
            var enumerator = new MMDeviceEnumerator();
            var defaultDevice = enumerator.GetDefaultAudioEndpoint(
                device.DataFlow == DataFlow.Capture ? DataFlow.Capture : DataFlow.Render,
                Role.Multimedia);
            return defaultDevice?.ID == device.ID;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsCommunicationDevice(MMDevice device)
    {
        try
        {
            var enumerator = new MMDeviceEnumerator();
            var commDevice = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Communications);
            return commDevice?.ID == device.ID;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 从注册表读取设备图标路径。路径格式参考 EarTrumpet 实现。
    /// </summary>
    private static string? GetDeviceIconPath(string deviceId)
    {
        try
        {
            // NAudio 设备 ID 包含 GUID，从注册表获取图标
            // 典型路径: HKCU\Software\Microsoft\Multimedia\Sound Mapper\<deviceId>
            using var key = Registry.CurrentUser.OpenSubKey(
                $@"Software\Microsoft\Multimedia\Sound Mapper\{deviceId}");
            return key?.GetValue("IconPath") as string;
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        _enumerator.Dispose();
    }
}
