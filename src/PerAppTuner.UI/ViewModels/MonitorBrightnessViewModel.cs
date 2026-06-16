using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Models;

namespace PerAppTuner.UI.ViewModels;

/// <summary>
/// 单个显示器的亮度 ViewModel。Slider 拖拽时仅更新本地值，
/// 松手后通过 OnDragCompleted 发送最终亮度到 IDisplayController。
/// </summary>
public partial class MonitorBrightnessViewModel : ObservableObject
{
    private readonly MonitorInfo _monitor;
    private readonly IDisplayController _displayController;
    private bool _isDragging;

    public MonitorBrightnessViewModel(MonitorInfo monitor, IDisplayController displayController)
    {
        _monitor = monitor;
        _displayController = displayController;
        _brightness = monitor.CurrentBrightness >= 0 ? monitor.CurrentBrightness : 50;
    }

    public string MonitorName => _monitor.Name;
    public string MonitorId => _monitor.Id;

    /// <summary>
    /// 调光模式文本：DDC 或 Gamma（UI 根据此值着色）。
    /// </summary>
    public string ModeText => _monitor.Mode switch
    {
        BrightnessMode.DdcHighLevel => "DDC",
        BrightnessMode.DdcLowLevel => "DDC",
        BrightnessMode.Gamma => "Gamma",
        _ => "DDC"
    };

    [ObservableProperty]
    private int _brightness;

    /// <summary>
    /// 滑块拖拽结束时发送最终值。拖拽过程中不触发 SetBrightness（节流由 Slider.Delay=300ms 保证）。
    /// </summary>
    public void OnDragCompleted()
    {
        _ = _displayController.SetBrightnessAsync(_monitor.Id, Brightness);
    }

    /// <summary>
    /// 设为默认亮度（后续规则编辑器使用）。
    /// </summary>
    [RelayCommand]
    public async Task RestoreDefaultAsync()
    {
        await _displayController.RestoreDefaultAsync();
        var current = await _displayController.GetBrightnessAsync(_monitor.Id);
        if (current >= 0)
            Brightness = current;
    }
}
