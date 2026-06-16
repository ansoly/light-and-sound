using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using PerAppTuner.UI.Views;
using PerAppTuner.UI.ViewModels;

namespace PerAppTuner.UI.Services;

/// <summary>
/// 管理 QuickFlyout 的弹出/关闭。在托盘图标附近定位 WPF Popup。
/// AD-01: 使用 WPF 原生 Popup 控件，启动时预加载 XAML 资源避免首弹出 GC 停顿。
/// </summary>
public sealed class FlyoutService : IDisposable
{
    private readonly QuickFlyoutViewModel _viewModel;
    private readonly QuickFlyout _flyout;
    private System.Windows.Controls.Primitives.Popup? _popup;
    private bool _isOpen;

    public FlyoutService(QuickFlyoutViewModel viewModel)
    {
        _viewModel = viewModel;
        _flyout = new QuickFlyout { DataContext = viewModel };

        // AD-01: 预加载 Flyout，触发 BAML 编译避免首弹出 GC 停顿 > 100ms
        _flyout.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        _flyout.Arrange(new Rect(0, 0, _flyout.DesiredSize.Width, _flyout.DesiredSize.Height));
    }

    /// <summary>
    /// 在托盘图标附近弹出 Flyout。
    /// </summary>
    public async Task ShowAsync(double screenX, double screenY)
    {
        if (_isOpen)
        {
            await HideAsync();
            return;
        }

        await _viewModel.OpenAsync();

        _popup = new System.Windows.Controls.Primitives.Popup
        {
            Child = _flyout,
            Placement = PlacementMode.AbsolutePoint,
            HorizontalOffset = screenX - _flyout.DesiredSize.Width / 2,
            VerticalOffset = screenY - _flyout.DesiredSize.Height - 8,
            AllowsTransparency = true,
            StaysOpen = false
        };

        _popup.Closed += (_, _) => HideAsync().Wait();
        _popup.IsOpen = true;
        _isOpen = true;
    }

    /// <summary>
    /// 关闭 Flyout。
    /// </summary>
    public async Task HideAsync()
    {
        _isOpen = false;
        if (_popup != null) _popup.IsOpen = false;
        _popup = null;
        await _viewModel.CloseAsync();
    }

    public bool IsOpen => _isOpen;

    public void Dispose()
    {
        if (_popup != null) _popup.IsOpen = false;
    }
}
