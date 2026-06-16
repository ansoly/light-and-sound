namespace PerAppTuner.Core.Models;

/// <summary>
/// 音频设备类型。
/// </summary>
public enum AudioDeviceType
{
    Output,
    Input,
    Communication
}

/// <summary>
/// 表示一个音频端点设备。
/// </summary>
public sealed class AudioDeviceInfo
{
    /// <summary>设备唯一标识（MMDevice ID）。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>设备友好名称（如 "扬声器 (Realtek Audio)"）。</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>设备图标路径（从注册表读取，可为空）。</summary>
    public string? IconPath { get; init; }

    /// <summary>设备类型。</summary>
    public AudioDeviceType Type { get; init; }

    /// <summary>当前是否为系统默认设备。</summary>
    public bool IsDefault { get; init; }

    /// <summary>当前音量 (0-100)。</summary>
    public int Volume { get; init; }

    /// <summary>是否已静音。</summary>
    public bool IsMuted { get; init; }
}
