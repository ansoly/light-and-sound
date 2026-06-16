using System.Runtime.InteropServices;
using PerAppTuner.Core.Models;

namespace PerAppTuner.Infrastructure.Windows.Display;

/// <summary>
/// DDC/CI 显示器亮度控制（Dxva2 P/Invoke）。
/// AD-03: 主路径，支持 HighLevel + LowLevel 双路径。
/// 每次调光前 Sleep(50ms) 避让 GPU 驱动的 EDID 查询周期。
/// </summary>
public sealed class DdcDisplayController
{
    // ────────── P/Invoke 声明 ──────────

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip,
        MonitorEnumProc lpfnEnum, IntPtr dwData);

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc,
        ref RECT lprcMonitor, IntPtr dwData);

    [DllImport("dxva2.dll")]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(
        IntPtr hMonitor, out uint pdwNumberOfPhysicalMonitors);

    [DllImport("dxva2.dll")]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(
        IntPtr hMonitor, uint dwPhysicalMonitorArraySize,
        [Out] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

    [DllImport("dxva2.dll")]
    private static extern bool DestroyPhysicalMonitors(
        uint dwPhysicalMonitorArraySize,
        [In] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

    [DllImport("dxva2.dll")]
    private static extern bool GetMonitorBrightness(
        IntPtr hMonitor, out uint pdwMinimumBrightness,
        out uint pdwCurrentBrightness, out uint pdwMaximumBrightness);

    [DllImport("dxva2.dll")]
    private static extern bool SetMonitorBrightness(
        IntPtr hMonitor, uint dwNewBrightness);

    [DllImport("dxva2.dll")]
    private static extern bool SetVCPFeature(
        IntPtr hMonitor, byte bVCPCode, uint dwNewValue);

    // ────────── 结构体 ──────────

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PHYSICAL_MONITOR
    {
        public IntPtr hPhysicalMonitor;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szPhysicalMonitorDescription;
    }

    // ────────── 公共方法 ──────────

    /// <summary>
    /// 获取所有支持 DDC/CI 的外接显示器。
    /// </summary>
    public List<MonitorInfo> GetMonitors()
    {
        var monitors = new List<MonitorInfo>();
        var index = 0;

        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero,
            (IntPtr hMonitor, IntPtr hdc, ref RECT lprcMonitor, IntPtr dwData) =>
            {
                try
                {
                    var monitor = GetMonitorInfo(hMonitor, index);
                    if (monitor != null)
                    {
                        monitors.Add(monitor);
                        index++;
                    }
                }
                catch { }
                return true;
            }, IntPtr.Zero);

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
            Thread.Sleep(50); // AD-03

            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out var count) || count == 0)
                return -1;

            var physicalMonitors = new PHYSICAL_MONITOR[count];
            if (!GetPhysicalMonitorsFromHMONITOR(hMonitor, count, physicalMonitors))
                return -1;

            try
            {
                if (GetMonitorBrightness(physicalMonitors[0].hPhysicalMonitor,
                        out var min, out var current, out var max))
                {
                    return NormalizeBrightness(current, min, max);
                }
            }
            finally
            {
                DestroyPhysicalMonitors(count, physicalMonitors);
            }
        }
        catch { }

        return -1;
    }

    /// <summary>
    /// 设置 DDC HighLevel 亮度 (0-100)。
    /// </summary>
    public bool SetBrightnessHighLevel(string monitorId, int brightness)
    {
        if (!TryParseMonitorId(monitorId, out var hMonitor))
            return false;

        try
        {
            Thread.Sleep(50);

            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out var count) || count == 0)
                return false;

            var physicalMonitors = new PHYSICAL_MONITOR[count];
            if (!GetPhysicalMonitorsFromHMONITOR(hMonitor, count, physicalMonitors))
                return false;

            try
            {
                GetMonitorBrightness(physicalMonitors[0].hPhysicalMonitor,
                    out var min, out _, out var max);

                var target = DenormalizeBrightness(brightness, min, max);
                return SetMonitorBrightness(physicalMonitors[0].hPhysicalMonitor, target);
            }
            finally
            {
                DestroyPhysicalMonitors(count, physicalMonitors);
            }
        }
        catch { }

        return false;
    }

    /// <summary>
    /// 设置 DDC LowLevel 亮度（VCP 代码 0x10）。
    /// </summary>
    public bool SetBrightnessLowLevel(string monitorId, int brightness)
    {
        if (!TryParseMonitorId(monitorId, out var hMonitor))
            return false;

        try
        {
            Thread.Sleep(50);

            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out var count) || count == 0)
                return false;

            var physicalMonitors = new PHYSICAL_MONITOR[count];
            if (!GetPhysicalMonitorsFromHMONITOR(hMonitor, count, physicalMonitors))
                return false;

            try
            {
                GetMonitorBrightness(physicalMonitors[0].hPhysicalMonitor,
                    out var min, out _, out var max);

                var target = DenormalizeBrightness(brightness, min, max);
                return SetVCPFeature(physicalMonitors[0].hPhysicalMonitor, 0x10, target);
            }
            finally
            {
                DestroyPhysicalMonitors(count, physicalMonitors);
            }
        }
        catch { }

        return false;
    }

    // ────────── 私有帮助方法 ──────────

    private static MonitorInfo? GetMonitorInfo(IntPtr hMonitor, int index)
    {
        if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out var count) || count == 0)
            return null;

        var physicalMonitors = new PHYSICAL_MONITOR[count];
        if (!GetPhysicalMonitorsFromHMONITOR(hMonitor, count, physicalMonitors))
            return null;

        try
        {
            var hasBrightness = GetMonitorBrightness(
                physicalMonitors[0].hPhysicalMonitor,
                out var min, out var current, out var max);

            return new MonitorInfo
            {
                Id = $"ddc_{hMonitor:X8}",
                Name = physicalMonitors[0].szPhysicalMonitorDescription,
                CurrentBrightness = hasBrightness ? NormalizeBrightness(current, min, max) : -1,
                Mode = hasBrightness ? BrightnessMode.DdcHighLevel : BrightnessMode.Gamma,
                IsPrimary = index == 0,
                MonitorIndex = index
            };
        }
        finally
        {
            DestroyPhysicalMonitors(count, physicalMonitors);
        }
    }

    private static int NormalizeBrightness(uint current, uint min, uint max)
    {
        if (max <= min) return (int)Math.Clamp(current, 0, 100);
        return (int)Math.Round((double)(current - min) / (max - min) * 100);
    }

    private static uint DenormalizeBrightness(int brightness, uint min, uint max)
    {
        if (max <= min) return (uint)Math.Clamp(brightness, 0, 100);
        return (uint)(min + (brightness / 100.0) * (max - min));
    }

    private static bool TryParseMonitorId(string monitorId, out IntPtr hMonitor)
    {
        hMonitor = IntPtr.Zero;
        if (!monitorId.StartsWith("ddc_") || monitorId.Length < 5)
            return false;

        var hexPart = monitorId[4..];
        return long.TryParse(hexPart, System.Globalization.NumberStyles.HexNumber,
            null, out var handle) && (hMonitor = (IntPtr)handle) != IntPtr.Zero;
    }
}
