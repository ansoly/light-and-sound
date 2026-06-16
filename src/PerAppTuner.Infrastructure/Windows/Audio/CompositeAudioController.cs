using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Models;

namespace PerAppTuner.Infrastructure.Windows.Audio;

/// <summary>
/// IAudioController 组合实现。
/// 聚合 NaudioDeviceEnumerator（枚举/音量）+ PolicyConfigAudioController（默认设备切换）。
/// AD-02: 对外只暴露 IAudioController 接口，外部不依赖具体实现类。
/// DI 注册为 Singleton。
/// </summary>
public sealed class CompositeAudioController : IAudioController, IDisposable
{
    private readonly NaudioDeviceEnumerator _enumerator;
    private readonly PolicyConfigAudioController _policyConfig;

    // 用户保存的默认配置
    private string? _defaultDeviceId;
    private AudioDeviceType _defaultRole;
    private int _defaultVolume = 50;

    public CompositeAudioController(
        NaudioDeviceEnumerator enumerator,
        PolicyConfigAudioController policyConfig)
    {
        _enumerator = enumerator;
        _policyConfig = policyConfig;
    }

    public Task<IReadOnlyList<AudioDeviceInfo>> GetDevicesAsync(CancellationToken ct = default)
    {
        return _enumerator.GetDevicesAsync(ct);
    }

    public Task<string?> GetDefaultDeviceIdAsync(AudioDeviceType role = AudioDeviceType.Output, CancellationToken ct = default)
    {
        return Task.FromResult(_enumerator.GetDefaultDeviceId(role));
    }

    public async Task<bool> SetDefaultDeviceAsync(string deviceId, AudioDeviceType role = AudioDeviceType.Output, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        // 尝试主路径 IPolicyConfig
        var result = await Task.Run(() => _policyConfig.SetDefaultEndpoint(deviceId, role), ct);
        if (result)
            return true;

        // 降级到 IPolicyConfigVista
        return await Task.Run(() => _policyConfig.SetDefaultEndpointFallback(deviceId), ct);
    }

    public Task<int> GetVolumeAsync(string deviceId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_enumerator.GetVolume(deviceId));
    }

    public Task SetVolumeAsync(string deviceId, int volume, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var clamped = Math.Clamp(volume, 0, 100);
        _enumerator.SetVolume(deviceId, clamped);
        return Task.CompletedTask;
    }

    public Task<bool> ToggleMuteAsync(string deviceId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_enumerator.ToggleMute(deviceId));
    }

    /// <summary>
    /// 保存当前默认设备和音量作为用户默认值。
    /// </summary>
    public async Task SaveCurrentAsDefaultAsync(CancellationToken ct = default)
    {
        var currentId = _enumerator.GetDefaultDeviceId(AudioDeviceType.Output);
        if (currentId == null)
            return;

        _defaultDeviceId = currentId;
        _defaultRole = AudioDeviceType.Output;
        _defaultVolume = _enumerator.GetVolume(currentId);
        await Task.CompletedTask;
    }

    /// <summary>
    /// 还原到用户保存的默认音频设备。无保存值时静默跳过。
    /// </summary>
    public async Task RestoreDefaultAsync(CancellationToken ct = default)
    {
        if (_defaultDeviceId == null)
            return;

        await SetDefaultDeviceAsync(_defaultDeviceId, _defaultRole, ct);
        await SetVolumeAsync(_defaultDeviceId, _defaultVolume, ct);
    }

    public void Dispose()
    {
        _enumerator.Dispose();
    }
}
