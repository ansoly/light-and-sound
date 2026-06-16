using System.Runtime.InteropServices;
using PerAppTuner.Core.Models;

namespace PerAppTuner.Infrastructure.Windows.Display;

/// <summary>
/// GDI Gamma Ramp 软件调光。仅作为 DDC 不可用时的最后兜底。
/// AD-03: UI 需提示"色彩可能轻微偏差"。
/// </summary>
public sealed class GammaDisplayController
{
    private const int GammaArraySize = 256;

    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateDC(string lpszDriver, string lpszDevice,
        string? lpszOutput, IntPtr lpInitData);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern bool SetDeviceGammaRamp(IntPtr hdc,
        [In] ushort[] lpRamp);

    [DllImport("gdi32.dll")]
    private static extern bool GetDeviceGammaRamp(IntPtr hdc,
        [Out] ushort[] lpRamp);

    /// <summary>
    /// 获取所有屏幕的 Gamma 信息。
    /// </summary>
    public List<MonitorInfo> GetMonitors()
    {
        var monitors = new List<MonitorInfo>();

        foreach (Screen screen in System.Windows.Forms.Screen.AllScreens)
        {
            var hdc = CreateDC("DISPLAY", screen.DeviceName, null, IntPtr.Zero);
            if (hdc == IntPtr.Zero) continue;

            try
            {
                monitors.Add(new MonitorInfo
                {
                    Id = $"gamma_{screen.DeviceName.Replace("\\", "_")}",
                    Name = screen.DeviceName,
                    CurrentBrightness = GetBrightnessFromGamma(hdc),
                    Mode = BrightnessMode.Gamma,
                    IsPrimary = screen.Primary,
                    MonitorIndex = monitors.Count
                });
            }
            finally
            {
                DeleteDC(hdc);
            }
        }

        return monitors;
    }

    /// <summary>
    /// 通过 GDI SetDeviceGammaRamp 调亮度。
    /// </summary>
    public bool SetBrightness(string monitorId, int brightness)
    {
        if (!TryParseMonitorId(monitorId, out var deviceName))
            return false;

        var hdc = CreateDC("DISPLAY", deviceName, null, IntPtr.Zero);
        if (hdc == IntPtr.Zero) return false;

        try
        {
            var ramp = new ushort[GammaArraySize];
            var amplitude = (ushort)(Math.Clamp(brightness, 0, 100) * 65535 / 100);

            for (int i = 0; i < GammaArraySize; i++)
                ramp[i] = (ushort)Math.Min((uint)i * amplitude / 255, 65535);

            return SetDeviceGammaRamp(hdc, ramp);
        }
        catch { }
        finally
        {
            DeleteDC(hdc);
        }

        return false;
    }

    private static int GetBrightnessFromGamma(IntPtr hdc)
    {
        try
        {
            var ramp = new ushort[GammaArraySize];
            if (!GetDeviceGammaRamp(hdc, ramp))
                return -1;

            return (int)Math.Round(ramp[255] / 65535.0 * 100);
        }
        catch { }

        return -1;
    }

    private static bool TryParseMonitorId(string monitorId, out string deviceName)
    {
        deviceName = string.Empty;
        if (!monitorId.StartsWith("gamma_")) return false;

        deviceName = monitorId[6..].Replace("_", "\\");
        return !string.IsNullOrEmpty(deviceName);
    }
}
