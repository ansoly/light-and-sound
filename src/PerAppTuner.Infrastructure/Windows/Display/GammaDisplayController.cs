using PerAppTuner.Core.Models;
using Windows.Win32;
using Windows.Win32.Graphics.Gdi;

namespace PerAppTuner.Infrastructure.Windows.Display;

/// <summary>
/// GDI Gamma Ramp 软件调光。仅作为 DDC 不可用时的最后兜底。
/// AD-03: UI 需提示"色彩可能轻微偏差"。
/// 关联风险 R6: Win11 24H2 可能进一步收紧 Gamma 路径。
/// </summary>
public sealed class GammaDisplayController
{
    private const int GammaArraySize = 256;

    /// <summary>
    /// 获取所有屏幕的 Gamma 信息。每块屏幕均可用此控制器（不含 DDC 依赖）。
    /// </summary>
    public List<MonitorInfo> GetMonitors()
    {
        var monitors = new List<MonitorInfo>();

        foreach (Screen screen in System.Windows.Forms.Screen.AllScreens)
        {
            var hdc = PInvoke.CreateDC("DISPLAY", screen.DeviceName, null, null);
            if (hdc == HDC.Null)
                continue;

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
                PInvoke.DeleteDC(hdc);
            }
        }

        return monitors;
    }

    /// <summary>
    /// 通过 GDI SetDeviceGammaRamp 调亮度。
    /// 原理：降低 Gamma 曲线幅度使画面变暗。
    /// </summary>
    public bool SetBrightness(string monitorId, int brightness)
    {
        if (!TryParseMonitorId(monitorId, out var deviceName))
            return false;

        var hdc = PInvoke.CreateDC("DISPLAY", deviceName, null, null);
        if (hdc == HDC.Null)
            return false;

        try
        {
            // 构建 Gamma 斜坡：brightness 0-100 映射到幅度 0-65535
            var amplitude = (ushort)(brightness * 65535 / 100);

            ushort[] red = new ushort[GammaArraySize];
            ushort[] green = new ushort[GammaArraySize];
            ushort[] blue = new ushort[GammaArraySize];

            for (int i = 0; i < GammaArraySize; i++)
            {
                var value = (ushort)Math.Min((uint)((ulong)i * amplitude / 255), 65535);
                red[i] = value;
                green[i] = value;
                blue[i] = value;
            }

            return PInvoke.SetDeviceGammaRamp(hdc, red, green, blue);
        }
        catch
        {
            return false;
        }
        finally
        {
            PInvoke.DeleteDC(hdc);
        }
    }

    /// <summary>
    /// 从当前 Gamma 曲线估算亮度百分比（近似值）。
    /// </summary>
    private static int GetBrightnessFromGamma(HDC hdc)
    {
        try
        {
            ushort[] red = new ushort[GammaArraySize];
            ushort[] green = new ushort[GammaArraySize];
            ushort[] blue = new ushort[GammaArraySize];

            if (!PInvoke.GetDeviceGammaRamp(hdc, red, green, blue))
                return -1;

            // 以绿色通道 255 处的值估算亮度
            var maxValue = green[255];
            return (int)Math.Round(maxValue / 65535.0 * 100);
        }
        catch
        {
            return -1;
        }
    }

    private static bool TryParseMonitorId(string monitorId, out string deviceName)
    {
        deviceName = string.Empty;
        if (!monitorId.StartsWith("gamma_"))
            return false;

        deviceName = monitorId[6..].Replace("_", "\\");
        return !string.IsNullOrEmpty(deviceName);
    }
}
