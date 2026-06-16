using System.Runtime.InteropServices;

namespace PerAppTuner.Infrastructure.Windows.Audio;

/// <summary>
/// IPolicyConfig / IPolicyConfigVista 手动 COM 定义。
/// 这些接口未在公开 Windows SDK 中记录，CsWin32 无法生成。
/// AD-02 例外：仅此文件允许手写 ComImport，因为不存在公开元数据。
/// </summary>

/// <summary>ERole 枚举（对应 mmdeviceapi.h）。</summary>
internal enum ERole
{
    eMultimedia = 0,
    eCommunications = 1
}

/// <summary>
/// IPolicyConfig — 通过此 COM 接口设置默认音频端点。
/// CLSID: {870AF99C-171D-4F9E-AF0D-E63DF40C2BC9}
/// </summary>
[ComImport]
[Guid("F8679F50-850A-41CF-9A67-1AFF2A66C5E5")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPolicyConfig
{
    [PreserveSig]
    int GetMixFormat(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        IntPtr ppFormat);

    [PreserveSig]
    int GetDeviceFormat(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        [In] int bDefault,
        IntPtr ppFormat);

    [PreserveSig]
    int ResetDeviceFormat(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName);

    [PreserveSig]
    int SetDeviceFormat(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        [In] IntPtr pEndpointFormat,
        [In] IntPtr mixFormat);

    [PreserveSig]
    int GetProcessingPeriod(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        [In] int bDefault,
        IntPtr pmftDefaultPeriod,
        IntPtr pmftMinimumPeriod);

    [PreserveSig]
    int SetProcessingPeriod(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        IntPtr pmftPeriod);

    [PreserveSig]
    int GetShareMode(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        IntPtr pMode);

    [PreserveSig]
    int SetShareMode(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        IntPtr mode);

    [PreserveSig]
    int GetPropertyValue(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        [In] int bFxStore,
        [In] IntPtr key,
        IntPtr pv);

    [PreserveSig]
    int SetPropertyValue(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        [In] int bFxStore,
        [In] IntPtr key,
        [In] IntPtr pv);

    [PreserveSig]
    int SetDefaultEndpoint(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        [In] ERole eRole);
}

/// <summary>
/// IPolicyConfigVista — 旧版 Win7/Vista 降级路径。
/// CLSID: {294935CE-F637-4E7C-A41B-AB255460B862}
/// </summary>
[ComImport]
[Guid("568B9108-44BF-40B4-9006-86AFE5B5A620")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPolicyConfigVista
{
    [PreserveSig]
    int GetMixFormat(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        IntPtr ppFormat);

    [PreserveSig]
    int GetDeviceFormat(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        [In] int bDefault,
        IntPtr ppFormat);

    [PreserveSig]
    int ResetDeviceFormat(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName);

    [PreserveSig]
    int SetDeviceFormat(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        [In] IntPtr pEndpointFormat,
        [In] IntPtr mixFormat);

    [PreserveSig]
    int GetProcessingPeriod(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        [In] int bDefault,
        IntPtr pmftDefaultPeriod,
        IntPtr pmftMinimumPeriod);

    [PreserveSig]
    int SetProcessingPeriod(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        IntPtr pmftPeriod);

    [PreserveSig]
    int GetShareMode(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        IntPtr pMode);

    [PreserveSig]
    int SetShareMode(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        IntPtr mode);

    [PreserveSig]
    int GetPropertyValue(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        [In] int bFxStore,
        [In] IntPtr key,
        IntPtr pv);

    [PreserveSig]
    int SetPropertyValue(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        [In] int bFxStore,
        [In] IntPtr key,
        [In] IntPtr pv);

    [PreserveSig]
    int SetDefaultEndpoint(
        [In][MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
        [In] ERole eRole);
}
