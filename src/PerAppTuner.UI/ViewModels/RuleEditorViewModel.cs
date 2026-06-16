using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Models;
using PerAppTuner.Infrastructure.Windows.Process;

namespace PerAppTuner.UI.ViewModels;

/// <summary>
/// 规则编辑器 ViewModel。支持新增和编辑已有规则。
/// </summary>
public partial class RuleEditorViewModel : ObservableObject
{
    private readonly IAudioController _audioController;
    private readonly IDisplayController _displayController;
    private readonly Rule? _existingRule;

    [ObservableProperty] private Guid _ruleId;
    [ObservableProperty] private string _ruleName = string.Empty;
    [ObservableProperty] private string _processName = string.Empty;
    [ObservableProperty] private string? _selectedAudioDeviceId;
    [ObservableProperty] private int _brightness = 50;
    [ObservableProperty] private int _selectedMonitorIndex = -1; // -1 = all
    [ObservableProperty] private bool _isEnabled = true;
    [ObservableProperty] private string _validationError = string.Empty;

    [ObservableProperty]
    private ObservableCollection<AppSelectorService.AppEntry> _appSuggestions = [];

    [ObservableProperty]
    private ObservableCollection<AudioDeviceInfo> _audioDevices = [];

    [ObservableProperty]
    private ObservableCollection<MonitorInfo> _monitors = [];

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    public bool HasValidationError => !string.IsNullOrWhiteSpace(ValidationError);
    public bool CanSave => !string.IsNullOrWhiteSpace(ProcessName);
    public bool IsExistingRule => _existingRule != null;

    /// <summary>编辑已有规则时点击删除触发。</summary>
    public event Action? DeleteRequested;

    partial void OnProcessNameChanged(string value)
    {
        OnPropertyChanged(nameof(CanSave));
    }

    public RuleEditorViewModel(
        IAudioController audioController,
        IDisplayController displayController,
        Rule? existingRule = null)
    {
        _audioController = audioController;
        _displayController = displayController;
        _existingRule = existingRule;

        if (existingRule != null)
        {
            LoadExistingRule(existingRule);
        }
    }

    /// <summary>
    /// 初始化：加载音频设备和显示器列表。
    /// </summary>
    [RelayCommand]
    public async Task InitializeAsync()
    {
        try
        {
            var devices = await _audioController.GetDevicesAsync();
            AudioDevices = new ObservableCollection<AudioDeviceInfo>(devices);

            var monitors = await _displayController.GetMonitorsAsync();
            Monitors = new ObservableCollection<MonitorInfo>(monitors);
        }
        catch { }
    }

    /// <summary>
    /// 搜索应用（模糊匹配运行进程 + 开始菜单快捷方式）。
    /// </summary>
    [RelayCommand]
    public void SearchApps()
    {
        var results = string.IsNullOrWhiteSpace(SearchQuery)
            ? AppSelectorService.GetAllApps()
            : AppSelectorService.Search(SearchQuery);

        AppSuggestions = new ObservableCollection<AppSelectorService.AppEntry>(
            results.Take(20));
    }

    /// <summary>
    /// 选择应用后自动填入进程名。
    /// </summary>
    [RelayCommand]
    public void SelectApp(AppSelectorService.AppEntry entry)
    {
        ProcessName = entry.ProcessName;
        if (string.IsNullOrWhiteSpace(RuleName))
            RuleName = entry.DisplayName;
    }

    /// <summary>
    /// 保存规则。
    /// </summary>
    [RelayCommand]
    public async Task<Rule?> SaveAsync()
    {
        // 验证
        if (string.IsNullOrWhiteSpace(ProcessName))
        {
            ValidationError = "请选择或输入关联应用";
            return null;
        }

        ValidationError = string.Empty;

        var rule = new Rule
        {
            Id = _existingRule?.Id ?? Guid.NewGuid(),
            Name = string.IsNullOrWhiteSpace(RuleName) ? ProcessName : RuleName,
            Enabled = IsEnabled,
            Match = new MatchCondition { Type = MatchType.ProcessName, Value = ProcessName },
            OnStart = new RuleAction
            {
                Audio = SelectedAudioDeviceId != null
                    ? new AudioAction { DeviceId = SelectedAudioDeviceId, SkipIfSame = true }
                    : null,
                Brightness = new BrightnessAction
                {
                    Percent = Brightness,
                    MonitorIndex = SelectedMonitorIndex
                }
            },
            OnExit = new RuleAction
            {
                Audio = new AudioAction { Restore = true },
                Brightness = new BrightnessAction { Restore = true }
            }
        };

        return await Task.FromResult(rule);
    }

    /// <summary>
    /// 删除当前编辑的规则。
    /// </summary>
    [RelayCommand]
    public void Delete()
    {
        DeleteRequested?.Invoke();
    }

    private void LoadExistingRule(Rule rule)
    {
        RuleId = rule.Id;
        RuleName = rule.Name;
        ProcessName = rule.Match.Value;
        IsEnabled = rule.Enabled;
        SelectedAudioDeviceId = rule.OnStart.Audio?.DeviceId;
        Brightness = rule.OnStart.Brightness?.Percent ?? 50;
        SelectedMonitorIndex = rule.OnStart.Brightness?.MonitorIndex ?? -1;
    }
}
