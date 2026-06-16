using PerAppTuner.Core.Models;
using Windows.Win32;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.Devices.Display;

namespace PerAppTuner.Infrastructure.Windows.Display;

/// <summary>
/// DDC/CI 显示器亮度控制（Dxva2 P/Invoke）。
/// AD-03: 主路径，支持 HighLevel + LowLevel 双路径。
/// 每次调光前 Sleep(50ms) 避让 GPU 驱动的 EDID 查询周期。
/// </summary>
public sealed class DdcDisplayController
{
    /// <summary>
    /// 获取所有支持 DDC/CI 的外接显示器。
    /// </summary>
    public List<MonitorInfo> GetMonitors()
    {
        var monitors = new List<MonitorInfo>();

        // 枚举所有显示器 HMONITOR
        PInvoke.EnumDisplayMonitors(
            HDC.Null,
            lpRect: null,
            callback: (HMONITOR hMonitor, HDC hdc, ref RECT rect, LPARAM lParam) =>
            {
                try
                {
                    var monitor = GetMonitorInfo(hMonitor, monitors.Count);
                    if (monitor != null)
                        monitors.Add(monitor);
                }
                catch
                {
                    // 单个显示器枚举失败不中断其他显示器
                }
                return true; // 继续枚举
            },
            lParam: LPARAM.Null);

        return monitors;
    }

    /// <summary>
    /// 读取指定显示器的 DDC 亮度 (0-100)。
    /// </summary>
    public int GetBrightness(string monitorId)
    {
        if (!TryParseMonitorId(monitorId, out var hMonitor))
            return -1;

        try
        {
            Thread.Sleep(50); // AD-03: 避让 EDID 查询
            var physicalMonitors = GetPhysicalMonitors(hMonitor);
            if (physicalMonitors.Length == 0)
                return -1;

            try
            {
                uint min = 0, current = 0, max = 0;
                var result = PInvoke.GetMonitorBrightness(
                    physicalMonitors[0].hPhysicalMonitor,
                    ref min,
                    ref current,
                    ref max);

                if (result)
                    return NormalizeBrightness(current, min, max);
            }
            finally
            {
                DestroyPhysicalMonitors(physicalMonitors);
            }
        }
        catch
        {
            return -1;
        }
    }

    /// <summary>
    /// 设置 DDC HighLevel 亮度 (0-100)。返回 true 表示成功。
    /// </summary>
    public bool SetBrightnessHighLevel(string monitorId, int brightness)
    {
        if (!TryParseMonitorId(monitorId, out var hMonitor))
            return false;

        try
        {
            Thread.Sleep(50); // AD-03: 避让 EDID 查询
            var physicalMonitors = GetPhysicalMonitors(hMonitor);
            if (physicalMonitors.Length == 0)
                return false;

            try
            {
                // 先读取范围，计算目标值
                uint min = 0, current = 0, max = 100;
                PInvoke.GetMonitorBrightness(
                    physicalMonitors[0].hPhysicalMonitor,
                    ref min, ref current, ref max);

                var target = DenormalizeBrightness(brightness, min, max);
                PInvoke.SetMonitorBrightness(physicalMonitors[0].hPhysicalMonitor, target);
                return true;
            }
            finally
            {
                DestroyPhysicalMonitors(physicalMonitors);
            }
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 设置 DDC LowLevel 亮度（VCP 代码 0x10，直接发送 VCP 命令）。
    /// 作为 HighLevel 失败后的降级路径。
    /// </summary>
    public bool SetBrightnessLowLevel(string monitorId, int brightness)
    {
        if (!TryParseMonitorId(monitorId, out var hMonitor))
            return false;

        try
        {
            Thread.Sleep(50);
            var physicalMonitors = GetPhysicalMonitors(hMonitor);
            if (physicalMonitors.Length == 0)
                return false;

            try
            {
                // VCP code 0x10 = Brightness
                // 通过 SetVCPFeature 发送原始 VCP 命令
                uint min = 0, current = 0, max = 100;
                PInvoke.GetMonitorBrightness(
                    physicalMonitors[0].hPhysicalMonitor,
                    ref min, ref current, ref max);

                var target = DenormalizeBrightness(brightness, min, max);
                PInvoke.SetVCPFeature(
                    physicalMonitors[0].hPhysicalMonitor,
                    vcpCode: 0x10, // Brightness
                    newValue: target);
                return true;
            }
            finally
            {
                DestroyPhysicalMonitors(physicalMonitors);
            }
        }
        catch
        {
            return false;
        }
    }

    private static MonitorInfo? GetMonitorInfo(HMONITOR hMonitor, int index)
    {
        var physicalMonitors = GetPhysicalMonitors(hMonitor);
        if (physicalMonitors.Length == 0)
            return null;

        try
        {
            uint min = 0, current = 0, max = 0;
            var hasBrightness = PInvoke.GetMonitorBrightness(
                physicalMonitors[0].hPhysicalMonitor,
                ref min, ref current, ref max);

            return new MonitorInfo
            {
                Id = $"ddc_{hMonitor.Value:X8}",
                Name = physicalMonitors[0].szPhysicalMonitorDescription.ToString(),
                CurrentBrightness = hasBrightness ? NormalizeBrightness(current, min, max) : -1,
                Mode = hasBrightness ? BrightnessMode.DdcHighLevel : BrightnessMode.Gamma,
                IsPrimary = index == 0,
                MonitorIndex = index
            };
        }
        catch
        {
            return null;
        }
        finally
        {
            DestroyPhysicalMonitors(physicalMonitors);
        }
    }

    private static unsafe Windows.Win32.Devices.Display.PHYSICAL_MONITOR[] GetPhysicalMonitors(HMONITOR hMonitor)
    {
        uint count = 0;
        if (!PInvoke.GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, &count))
            return [];

        if (count == 0)
            return [];

        var monitors = new Windows.Win32.Devices.Display.PHYSICAL_MONITOR[count];
        fixed (Windows.Win32.Devices.Display.PHYSICAL_MONITOR* pMonitors = monitors)
        {
            if (!PInvoke.GetPhysicalMonitorsFromHMONITOR(hMonitor, count, pMonitors))
                return [];
        }
        return monitors;
    }

    /// <summary>
    /// AD-03: 必须在 finally 块中保证调用。
    /// </summary>
    private static unsafe void DestroyPhysicalMonitors(
        Windows.Win32.Devices.Display.PHYSICAL_MONITOR[] monitors)
    {
        fixed (Windows.Win32.Devices.Display.PHYSICAL_MONITOR* pMonitors = monitors)
        {
            PInvoke.DestroyPhysicalMonitors((uint)monitors.Length, pMonitors);
        }
    }

    /// <summary>
    /// 将 DDC 物理亮度值标准化为 0-100。
    /// </summary>
    private static int NormalizeBrightness(uint current, uint min, uint max)
    {
        if (max <= min)
            return (int)Math.Clamp(current, 0, 100);
        return (int)Math.Round((double)(current - min) / (max - min) * 100);
    }

    /// <summary>
    /// 将 0-100 亮度值映射回 DDC 物理范围。
    /// </summary>
    private static uint DenormalizeBrightness(int brightness, uint min, uint max)
    {
        if (max <= min)
            return (uint)Math.Clamp(brightness, 0, 100);
        return (uint)(min + (brightness / 100.0) * (max - min));
    }

    private static bool TryParseMonitorId(string monitorId, out HMONITOR hMonitor)
    {
        hMonitor = HMONITOR.Null;
        if (!monitorId.StartsWith("ddc_") || monitorId.Length < 5)
            return false;

        var hexPart = monitorId[4..];
        if (nint.TryParse(hexPart, System.Globalization.NumberStyles.HexNumber,
                null, out var handle))
        {
            hMonitor = new HMONITOR(handle);
            return hMonitor != HMONITOR.Null;
        }
        return false;
    }
}
