namespace PerAppTuner.Core.Models;

/// <summary>
/// 用户保存的默认音频配置。
/// </summary>
public sealed class AudioConfig
{
    /// <summary>默认输出设备 ID。</summary>
    public string? DeviceId { get; set; }

    /// <summary>默认音量 (0-100)。</summary>
    public int Volume { get; set; } = 50;

    /// <summary>保存时间。</summary>
    public DateTime SavedAt { get; set; } = DateTime.UtcNow;
}
