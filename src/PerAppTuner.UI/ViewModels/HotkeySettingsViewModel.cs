using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Models;

namespace PerAppTuner.UI.ViewModels;

public partial class HotkeySettingsViewModel : ObservableObject
{
    private readonly IHotkeyService _hotkeyService;
    private readonly IConfigStore _configStore;

    [ObservableProperty]
    private ObservableCollection<HotkeyItemViewModel> _bindings = [];

    [ObservableProperty]
    private string _conflictMessage = string.Empty;

    // 出厂默认绑定
    public static readonly List<HotkeyBinding> Defaults =
    [
        new() { ActionId = "toggle_audio_panel", Modifiers = KeyModifiers.Ctrl | KeyModifiers.Alt, Key = (int)System.Windows.Forms.Keys.A, IsDefault = true },
        new() { ActionId = "toggle_brightness_panel", Modifiers = KeyModifiers.Ctrl | KeyModifiers.Alt, Key = (int)System.Windows.Forms.Keys.B, IsDefault = true },
        new() { ActionId = "restore_default_audio", Modifiers = KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Shift, Key = (int)System.Windows.Forms.Keys.A, IsDefault = true },
        new() { ActionId = "restore_default_brightness", Modifiers = KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Shift, Key = (int)System.Windows.Forms.Keys.B, IsDefault = true },
        new() { ActionId = "pause_all_rules", Modifiers = KeyModifiers.Ctrl | KeyModifiers.Alt, Key = (int)System.Windows.Forms.Keys.P, IsDefault = true }
    ];

    public HotkeySettingsViewModel(IHotkeyService hotkeyService, IConfigStore configStore)
    {
        _hotkeyService = hotkeyService;
        _configStore = configStore;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        var saved = await _configStore.LoadAsync<List<HotkeyBinding>>("HotkeyBindings")
            ?? Defaults;

        Bindings = new ObservableCollection<HotkeyItemViewModel>(
            saved.Select(b => new HotkeyItemViewModel(b, this)));
    }

    /// <summary>
    /// 重新绑定快捷键（录制模式）。
    /// </summary>
    public void StartCapture(HotkeyItemViewModel item)
    {
        item.IsCapturing = true;
        ConflictMessage = string.Empty;
    }

    /// <summary>
    /// 完成录制：检查冲突，注册新快捷键。
    /// </summary>
    public async Task ApplyCaptureAsync(HotkeyItemViewModel item, KeyModifiers modifiers, int key)
    {
        item.IsCapturing = false;

        // 检查冲突
        var existing = Bindings.FirstOrDefault(b =>
            b != item && b.Modifiers == modifiers && b.Key == key);
        if (existing != null)
        {
            ConflictMessage = $"冲突 / Conflict: {existing.ActionName}";
            return;
        }

        // 注销旧键
        _hotkeyService.Unregister(item.ToBinding());
        // 更新绑定
        item.Modifiers = modifiers;
        item.Key = key;
        item.IsDefault = false;

        // 注册新键
        var registered = _hotkeyService.Register(item.ToBinding());
        if (!registered)
        {
            ConflictMessage = "快捷键已被占用 / Shortcut already in use";
            return;
        }

        ConflictMessage = string.Empty;
        await SaveAsync();
    }

    [RelayCommand]
    public async Task ResetToDefaultAsync()
    {
        _hotkeyService.UnregisterAll();

        Bindings = new ObservableCollection<HotkeyItemViewModel>(
            Defaults.Select(b => new HotkeyItemViewModel(b, this)));

        foreach (var item in Bindings)
        {
            _hotkeyService.Register(item.ToBinding());
        }

        ConflictMessage = string.Empty;
        await SaveAsync();
    }

    private async Task SaveAsync()
    {
        var list = Bindings.Select(b => b.ToBinding()).ToList();
        await _configStore.SaveAsync("HotkeyBindings", list);
    }
}

/// <summary>
/// 单条快捷键绑定 ViewModel。
/// </summary>
public partial class HotkeyItemViewModel : ObservableObject
{
    private readonly HotkeySettingsViewModel _parent;

    [ObservableProperty] private string _actionId = string.Empty;
    [ObservableProperty] private KeyModifiers _modifiers;
    [ObservableProperty] private int _key;
    [ObservableProperty] private bool _isDefault;
    [ObservableProperty] private bool _isCapturing;

    // T1-008: 动作显示名映射。切换到 Resources.resx 后可替换为 ResourceManager 读取。
    private static readonly Dictionary<string, string> ActionDisplayNames = new()
    {
        ["toggle_audio_panel"] = "切换音频面板 / Toggle Audio Panel",
        ["toggle_brightness_panel"] = "切换亮度面板 / Toggle Brightness Panel",
        ["restore_default_audio"] = "还原音频默认 / Restore Audio Default",
        ["restore_default_brightness"] = "还原亮度默认 / Restore Brightness Default",
        ["pause_all_rules"] = "暂停所有规则 / Pause All Rules"
    };

    public string ActionName => ActionDisplayNames.TryGetValue(ActionId, out var name) ? name : ActionId;

    public string BindingText
    {
        get
        {
            if (IsCapturing) return "按下组合键… / Press keys…";
            var modText = ToBinding().ModifierText();
            var keyText = ((System.Windows.Forms.Keys)Key).ToString();
            return string.IsNullOrEmpty(modText) ? keyText : $"{modText}+{keyText}";
        }
    }

    public HotkeyItemViewModel(HotkeyBinding binding, HotkeySettingsViewModel parent)
    {
        _parent = parent;
        ActionId = binding.ActionId;
        Modifiers = binding.Modifiers;
        Key = binding.Key;
        IsDefault = binding.IsDefault;
    }

    public HotkeyBinding ToBinding() => new()
    {
        ActionId = ActionId,
        Modifiers = Modifiers,
        Key = Key,
        IsDefault = IsDefault
    };
}
