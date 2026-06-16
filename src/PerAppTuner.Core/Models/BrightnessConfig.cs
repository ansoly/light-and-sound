namespace PerAppTuner.Core.Models;

/// <summary>
/// 用户保存的默认亮度配置（每个显示器一条）。
/// </summary>
public sealed class BrightnessConfig
{
    /// <summary>显示器 ID。</summary>
    public string MonitorId { get; set; } = string.Empty;

    /// <summary>默认亮度 (0-100)。</summary>
    public int Brightness { get; set; } = 50;

    /// <summary>保存时间。</summary>
    public DateTime SavedAt { get; set; } = DateTime.UtcNow;
}
