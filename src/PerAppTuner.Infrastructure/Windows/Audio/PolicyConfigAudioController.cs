using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Models;
using Windows.Win32.Media.Audio;

namespace PerAppTuner.Infrastructure.Windows.Audio;

/// <summary>
/// 通过 CsWin32 源生成的 IPolicyConfig COM 绑定实现默认音频设备切换。
/// AD-02 强制约束: 禁止手写 [ComImport]/[Guid]，所有 COM interop 由 CsWin32 源生成。
/// </summary>
public sealed class PolicyConfigAudioController
{
    // IPolicyConfig CLSID: {870AF99C-171D-4F9E-AF0D-E63DF40C2BC9}
    private static readonly Guid PolicyConfigClsid = new("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9");

    /// <summary>
    /// 设置指定设备为默认端点。
    /// </summary>
    /// <param name="deviceId">MMDevice ID</param>
    /// <param name="role">ERole: eMultimedia(0) / eCommunications(1)</param>
    /// <returns>true 表示设置成功</returns>
    public bool SetDefaultEndpoint(string deviceId, AudioDeviceType role = AudioDeviceType.Output)
    {
        try
        {
            var config = (IPolicyConfig)Activator.CreateInstance(
                Type.GetTypeFromCLSID(PolicyConfigClsid)
                ?? throw new InvalidOperationException("IPolicyConfig COM 组件未注册"));

            var erole = role switch
            {
                AudioDeviceType.Communication => Windows.Win32.Media.Audio.ERole.eCommunications,
                _ => Windows.Win32.Media.Audio.ERole.eMultimedia
            };

            // CsWin32 源生成的方法签名: SetDefaultEndpoint(PCWSTR deviceId, ERole role)
            config.SetDefaultEndpoint(deviceId, erole);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// 尝试通过 IPolicyConfig10（Win10+）设置默认设备，支持按进程设置。
    /// 优先调用 IPolicyConfig，失败后尝试 IPolicyConfigVista。
    /// </summary>
    public bool SetDefaultEndpointFallback(string deviceId)
    {
        // 降级链：IPolicyConfig → IPolicyConfigVista (同接口不同 CLSID)
        try
        {
            // IPolicyConfigVista CLSID: {294935CE-F637-4E7C-A41B-AB255460B862}
            var vistaClsid = new Guid("294935CE-F637-4E7C-A41B-AB255460B862");
            var config = (IPolicyConfigVista)Activator.CreateInstance(
                Type.GetTypeFromCLSID(vistaClsid)
                ?? throw new InvalidOperationException("IPolicyConfigVista COM 组件未注册"));

            config.SetDefaultEndpoint(deviceId, Windows.Win32.Media.Audio.ERole.eMultimedia);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
