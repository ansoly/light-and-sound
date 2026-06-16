using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Models;

namespace PerAppTuner.UI.ViewModels;

/// <summary>
/// 托盘快速面板 ViewModel。管理音频设备列表和亮度显示器列表。
/// 通过 WeakReferenceMessenger 与 MainViewModel 通信。
/// </summary>
public partial class QuickFlyoutViewModel : ObservableObject
{
    private readonly IAudioController _audioController;
    private readonly IDisplayController _displayController;
    private readonly IRuleEngine _ruleEngine;

    public QuickFlyoutViewModel(
        IAudioController audioController,
        IDisplayController displayController,
        IRuleEngine ruleEngine)
    {
        _audioController = audioController;
        _displayController = displayController;
        _ruleEngine = ruleEngine;
    }

    /// <summary>
    /// 音频设备列表。
    /// </summary>
    [ObservableProperty]
    private ObservableCollection<AudioDeviceViewModel> _audioDevices = [];

    /// <summary>
    /// 显示器列表（含亮度滑块）。
    /// </summary>
    [ObservableProperty]
    private ObservableCollection<MonitorBrightnessViewModel> _monitors = [];

    /// <summary>
    /// Flyout 是否可见。
    /// </summary>
    [ObservableProperty]
    private bool _isOpen;

    /// <summary>
    /// Flyout 中点击设置按钮时触发。
    /// </summary>
    public event Action? SettingsRequested;

    /// <summary>
    /// 弹出 Flyout 并刷新所有设备。
    /// </summary>
    [RelayCommand]
    public async Task OpenAsync()
    {
        IsOpen = true;
        var audioTask = RefreshAudioAsync();
        var displayTask = RefreshMonitorsAsync();
        await Task.WhenAll(audioTask, displayTask);
    }

    /// <summary>
    /// 关闭 Flyout。同步清空列表。
    /// </summary>
    [RelayCommand]
    public void Close()
    {
        IsOpen = false;
        AudioDevices.Clear();
        Monitors.Clear();
    }

    /// <summary>
    /// 异步关闭（供 FlyoutService 调用）。
    /// </summary>
    public Task CloseAsync()
    {
        Close();
        return Task.CompletedTask;
    }

    /// <summary>
    /// 刷新音频设备列表。
    /// </summary>
    [RelayCommand]
    public async Task RefreshAudioAsync()
    {
        try
        {
            var devices = await _audioController.GetDevicesAsync();
            AudioDevices.Clear();
            foreach (var device in devices)
                AudioDevices.Add(new AudioDeviceViewModel(device, _audioController));
        }
        catch { }
    }

    /// <summary>
    /// 刷新显示器列表。
    /// </summary>
    [RelayCommand]
    public async Task RefreshMonitorsAsync()
    {
        try
        {
            var monitors = await _displayController.GetMonitorsAsync();
            Monitors.Clear();
            foreach (var m in monitors)
                Monitors.Add(new MonitorBrightnessViewModel(m, _displayController));
        }
        catch { }
    }

    /// <summary>
    /// 一键还原默认音频+亮度。
    /// </summary>
    [RelayCommand]
    public async Task RestoreDefaultsAsync()
    {
        try
        {
            await _ruleEngine.RestoreDefaultsAsync();
            await RefreshAudioAsync();
            await RefreshMonitorsAsync();
        }
        catch { }
    }

    /// <summary>
    /// 打开设置窗口。
    /// </summary>
    [RelayCommand]
    public void OpenSettings()
    {
        SettingsRequested?.Invoke();
    }
}

/// <summary>
/// 单个音频设备的 ViewModel，用于 Flyout 列表项。
/// </summary>
public partial class AudioDeviceViewModel : ObservableObject
{
    private readonly AudioDeviceInfo _device;
    private readonly IAudioController _audioController;

    public AudioDeviceViewModel(AudioDeviceInfo device, IAudioController audioController)
    {
        _device = device;
        _audioController = audioController;
        _volume = device.Volume;
    }

    public string DeviceName => _device.Name;
    public bool IsDefault => _device.IsDefault;
    public AudioDeviceType DeviceType => _device.Type;

    /// <summary>
    /// 设备类型图标文本（🔊 输出 / 🎤 输入 / 📞 通信）。
    /// </summary>
    public string IconText => DeviceType switch
    {
        AudioDeviceType.Output => "🔊",
        AudioDeviceType.Input => "🎤",
        AudioDeviceType.Communication => "📞",
        _ => "🔊"
    };

    [ObservableProperty]
    private int _volume;

    /// <summary>
    /// 音量变更时调用控制器（Slider Delay=100ms 节流）。
    /// </summary>
    partial void OnVolumeChanged(int value)
    {
        _ = _audioController.SetVolumeAsync(_device.Id, value);
    }

    /// <summary>
    /// 设为默认设备。
    /// </summary>
    [RelayCommand]
    public async Task SetDefaultAsync()
    {
        await _audioController.SetDefaultDeviceAsync(_device.Id, _device.Type);
    }
}
