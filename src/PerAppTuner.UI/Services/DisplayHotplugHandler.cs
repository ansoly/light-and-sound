using System.Windows.Interop;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.UI.ViewModels;

namespace PerAppTuner.UI.Services;

/// <summary>
/// 显示器热插拔监听。通过 WndProc 监听 WM_DISPLAYCHANGE，
/// 显示器插入/移除时刷新 Flyout 并重置降级状态。
/// </summary>
public sealed class DisplayHotplugHandler : IDisposable
{
    private const int WmDisplayChange = 0x007E;

    private readonly IDisplayController _displayController;
    private readonly QuickFlyoutViewModel? _flyoutVm;
    private HwndSource? _hwndSource;

    public DisplayHotplugHandler(
        IDisplayController displayController,
        QuickFlyoutViewModel? flyoutVm = null)
    {
        _displayController = displayController;
        _flyoutVm = flyoutVm;
    }

    /// <summary>
    /// 绑定到主窗口 HWND 以接收 WM_DISPLAYCHANGE。
    /// </summary>
    public void Initialize(IntPtr hwnd)
    {
        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmDisplayChange)
        {
            OnDisplayChanged();
            handled = false; // 让系统继续处理
        }
        return IntPtr.Zero;
    }

    private async void OnDisplayChanged()
    {
        try
        {
            // 刷新时重置所有降级缓存（新显示器优先尝试 DDC）
            _displayController.ResetAllDegradationStates();

            // 如果 Flyout 打开，刷新显示器列表
            if (_flyoutVm?.IsOpen == true)
            {
                await _flyoutVm.RefreshMonitorsCommand.ExecuteAsync(null);
            }
        }
        catch
        {
            // 热插拔处理失败不影响
        }
    }

    public void Dispose()
    {
        _hwndSource?.RemoveHook(WndProc);
    }
}
