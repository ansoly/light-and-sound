using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PerAppTuner.Core.Abstractions;

namespace PerAppTuner.UI.ViewModels;

public partial class FirstRunGuideViewModel : ObservableObject
{
    private readonly IAudioController _audioController;
    private readonly IDisplayController _displayController;
    private readonly IConfigStore _configStore;

    [ObservableProperty] private int _currentStep; // 0=介绍, 1=保存默认, 2=完成
    [ObservableProperty] private string? _currentAudioDevice;
    [ObservableProperty] private int _currentBrightness;
    [ObservableProperty] private bool _audioSaved;

    public FirstRunGuideViewModel(
        IAudioController audioController,
        IDisplayController displayController,
        IConfigStore configStore)
    {
        _audioController = audioController;
        _displayController = displayController;
        _configStore = configStore;
    }

    /// <summary>
    /// 检测当前音频设备和亮度，供用户确认保存。
    /// </summary>
    [RelayCommand]
    public async Task DetectCurrentAsync()
    {
        try
        {
            var devices = await _audioController.GetDevicesAsync();
            var defaultDevice = devices.FirstOrDefault(d => d.IsDefault);
            CurrentAudioDevice = defaultDevice?.Name ?? "未检测到";

            var monitors = await _displayController.GetMonitorsAsync();
            var first = monitors.FirstOrDefault();
            CurrentBrightness = first?.CurrentBrightness ?? 50;
        }
        catch
        {
            CurrentAudioDevice = "检测失败";
        }
    }

    /// <summary>
    /// 保存当前配置为用户默认。
    /// </summary>
    [RelayCommand]
    public async Task SaveDefaultsAsync()
    {
        await _audioController.SaveCurrentAsDefaultAsync();
        await _displayController.SaveCurrentAsDefaultAsync();
        AudioSaved = true;
    }

    /// <summary>
    /// 下一步。
    /// </summary>
    [RelayCommand]
    public async Task NextStepAsync()
    {
        if (CurrentStep == 0)
        {
            await DetectCurrentAsync();
        }
        CurrentStep++;
    }

    /// <summary>
    /// 跳过引导，标记完成。
    /// </summary>
    [RelayCommand]
    public async Task SkipAsync()
    {
        await _configStore.SaveAsync("FirstRunComplete", true);
    }

    /// <summary>
    /// 完成引导。
    /// </summary>
    [RelayCommand]
    public async Task CompleteAsync()
    {
        if (CurrentStep == 1 && !AudioSaved)
        {
            await SaveDefaultsAsync();
        }
        await _configStore.SaveAsync("FirstRunComplete", true);
    }
}
