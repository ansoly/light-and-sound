using PerAppTuner.Core.Models;

namespace PerAppTuner.Core.Abstractions;

/// <summary>
/// 音频设备控制抽象。所有音频操作（枚举、切换默认设备、音量控制、保存/还原默认配置）
/// 均通过此接口，外部不依赖具体实现。
/// AD-02: 实现由 PolicyConfigAudioController + NaudioDeviceEnumerator 组合完成。
/// </summary>
public interface IAudioController
{
    /// <summary>
    /// 获取所有活动音频端点设备列表。
    /// </summary>
    Task<IReadOnlyList<AudioDeviceInfo>> GetDevicesAsync(CancellationToken ct = default);

    /// <summary>
    /// 获取当前系统默认输出设备 ID。无设备时返回 null。
    /// </summary>
    Task<string?> GetDefaultDeviceIdAsync(AudioDeviceType role = AudioDeviceType.Output, CancellationToken ct = default);

    /// <summary>
    /// 设置指定设备为系统默认（支持 Output / Communication 角色）。
    /// </summary>
    /// <returns>true 表示切换成功。</returns>
    Task<bool> SetDefaultDeviceAsync(string deviceId, AudioDeviceType role = AudioDeviceType.Output, CancellationToken ct = default);

    /// <summary>
    /// 获取指定设备的音量 (0-100)。设备不存在返回 -1。
    /// </summary>
    Task<int> GetVolumeAsync(string deviceId, CancellationToken ct = default);

    /// <summary>
    /// 设置指定设备的音量 (0-100)，并自动取消静音。
    /// </summary>
    Task SetVolumeAsync(string deviceId, int volume, CancellationToken ct = default);

    /// <summary>
    /// 切换设备静音状态。返回切换后的状态。
    /// </summary>
    Task<bool> ToggleMuteAsync(string deviceId, CancellationToken ct = default);

    /// <summary>
    /// 保存当前音频设备配置为用户默认。
    /// </summary>
    Task SaveCurrentAsDefaultAsync(CancellationToken ct = default);

    /// <summary>
    /// 还原到用户保存的默认音频配置。
    /// </summary>
    Task RestoreDefaultAsync(CancellationToken ct = default);
}
