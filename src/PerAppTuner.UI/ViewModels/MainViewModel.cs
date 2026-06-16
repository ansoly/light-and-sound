using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Models;
using PerAppTuner.Core.Events;
using PerAppTuner.UI.Views;

namespace PerAppTuner.UI.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IConfigStore _configStore;
    private readonly IRuleEngine _ruleEngine;
    private readonly IAudioController _audioController;
    private readonly IDisplayController _displayController;

    [ObservableProperty]
    private ObservableCollection<RuleItemViewModel> _rules = [];

    [ObservableProperty]
    private bool _isPaused;

    public MainViewModel(
        IConfigStore configStore,
        IRuleEngine ruleEngine,
        IAudioController audioController,
        IDisplayController displayController)
    {
        _configStore = configStore;
        _ruleEngine = ruleEngine;
        _audioController = audioController;
        _displayController = displayController;

        WeakReferenceMessenger.Default.Register<RuleActivatedEvent>(this, (_, e) =>
        {
            System.Windows.Application.Current?.Dispatcher.Invoke(() => RefreshActiveStates());
        });
        WeakReferenceMessenger.Default.Register<RuleDeactivatedEvent>(this, (_, e) =>
        {
            System.Windows.Application.Current?.Dispatcher.Invoke(() => RefreshActiveStates());
        });
    }

    [RelayCommand]
    public async Task LoadRulesAsync()
    {
        var rules = await _configStore.LoadAsync<List<Rule>>("Rules") ?? [];
        Rules = new ObservableCollection<RuleItemViewModel>(
            rules.Select(r => new RuleItemViewModel(r)));
        RefreshActiveStates();
    }

    [RelayCommand]
    public async Task AddRuleAsync()
    {
        var editorVm = new RuleEditorViewModel(_audioController, _displayController);
        var window = new Views.RuleEditorWindow(editorVm) { Owner = System.Windows.Application.Current?.MainWindow };
        if (window.ShowDialog() == true && window.SavedRule != null)
        {
            Rules.Add(new RuleItemViewModel(window.SavedRule));
            await SaveAllRulesAsync();
        }
    }

    [RelayCommand]
    public async Task EditRuleAsync(RuleItemViewModel item)
    {
        var editorVm = new RuleEditorViewModel(_audioController, _displayController, item.Rule);
        var window = new Views.RuleEditorWindow(editorVm) { Owner = System.Windows.Application.Current?.MainWindow };
        window.ShowDialog();

        if (window.WasDeleted)
        {
            Rules.Remove(item);
            await SaveAllRulesAsync();
        }
        else if (window.DialogResult == true && window.SavedRule != null)
        {
            var index = Rules.IndexOf(item);
            if (index >= 0)
                Rules[index] = new RuleItemViewModel(window.SavedRule);
            await SaveAllRulesAsync();
        }
    }

    [RelayCommand]
    public async Task DeleteRuleAsync(RuleItemViewModel item)
    {
        var result = System.Windows.MessageBox.Show(
            $"确认删除规则 \"{item.Name}\"？",
            "删除规则",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Question);

        if (result == System.Windows.MessageBoxResult.Yes)
        {
            Rules.Remove(item);
            await SaveAllRulesAsync();
        }
    }

    [RelayCommand]
    public async Task ToggleRuleAsync(RuleItemViewModel item)
    {
        item.Rule.Enabled = !item.Rule.Enabled;
        item.IsEnabled = item.Rule.Enabled;
        await SaveAllRulesAsync();
    }

    [RelayCommand]
    public void TogglePause()
    {
        IsPaused = !IsPaused;
        _ruleEngine.IsPaused = IsPaused;
        SavePauseState();
    }

    private async Task SaveAllRulesAsync()
    {
        var rules = Rules.Select(r => r.Rule).ToList();
        await _configStore.SaveAsync("Rules", rules);
    }

    private async void SavePauseState()
    {
        await _configStore.SaveAsync("RulesPaused", IsPaused);
    }

    private void RefreshActiveStates()
    {
        var activeIds = _ruleEngine.GetActiveRules().Select(r => r.Id).ToHashSet();
        foreach (var item in Rules)
        {
            item.IsActive = activeIds.Contains(item.Rule.Id);
        }
    }
}

/// <summary>
/// 规则列表项 ViewModel。
/// </summary>
public partial class RuleItemViewModel : ObservableObject
{
    public Rule Rule { get; }

    [ObservableProperty] private bool _isEnabled;
    [ObservableProperty] private bool _isActive;

    public string Name => Rule.Name;
    public string ProcessName => Rule.Match.Value;

    public string AudioSummary => Rule.OnStart.Audio?.DeviceId != null
        ? Rule.OnStart.Audio.DeviceId[..Math.Min(Rule.OnStart.Audio.DeviceId.Length, 20)]
        : "不切换";

    public string BrightnessSummary => Rule.OnStart.Brightness?.Percent >= 0
        ? $"{Rule.OnStart.Brightness.Percent}%"
        : "不调节";

    public RuleItemViewModel(Rule rule)
    {
        Rule = rule;
        _isEnabled = rule.Enabled;
    }
}
