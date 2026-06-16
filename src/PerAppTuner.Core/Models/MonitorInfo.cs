namespace PerAppTuner.Core.Models;

/// <summary>
/// 调光模式。指示当前使用的亮度控制路径。
/// </summary>
public enum BrightnessMode
{
    /// <summary>DDC/CI HighLevel — 首选，通过 VESA MCCS 标准。</summary>
    DdcHighLevel,
    /// <summary>DDC/CI LowLevel — HighLevel 失败后的降级路径。</summary>
    DdcLowLevel,
    /// <summary>GDI Gamma Ramp — 软件调光兜底，色彩可能轻微偏差。</summary>
    Gamma
}

/// <summary>
/// 表示一台外接显示器及其亮度状态。
/// </summary>
public sealed record MonitorInfo
{
    /// <summary>内部标识（物理显示器 handle 或 GDI 屏幕索引）。</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>显示器友好名称（从 EDID 读取，如 "Dell U2723QE"）。</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>当前亮度 (0-100)。-1 表示无法读取。</summary>
    public int CurrentBrightness { get; init; } = -1;

    /// <summary>当前使用的调光模式。</summary>
    public BrightnessMode Mode { get; init; } = BrightnessMode.DdcHighLevel;

    /// <summary>是否为主显示器。</summary>
    public bool IsPrimary { get; init; }

    /// <summary>显示器在系统中的索引（0-based）。</summary>
    public int MonitorIndex { get; init; }
}
