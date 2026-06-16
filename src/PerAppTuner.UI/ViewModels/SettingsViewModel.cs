using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.UI.Services;

namespace PerAppTuner.UI.ViewModels;

/// <summary>
/// 设置窗口 ViewModel。
/// 绑定：自启开关、日志级别选择、诊断导出、关于信息。
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private readonly IAutoStartProvider _autoStart;
    private readonly IConfigStore _configStore;
    private readonly DiagnosticExporter _diagnosticExporter;

    [ObservableProperty]
    private bool _isAutoStartEnabled;

    [ObservableProperty]
    private string _selectedLogLevel = "Info";

    [ObservableProperty]
    private bool _isExporting;

    [ObservableProperty]
    private string _exportStatus = string.Empty;

    [ObservableProperty]
    private string _appVersion;

    public string[] LogLevels { get; } = ["Info", "Debug"];

    public string AppInfoLink => "https://github.com/PerAppTuner/PerAppTuner/blob/main/docs/architecture.json";

    public SettingsViewModel(
        IAutoStartProvider autoStart,
        IConfigStore configStore,
        DiagnosticExporter diagnosticExporter)
    {
        _autoStart = autoStart;
        _configStore = configStore;
        _diagnosticExporter = diagnosticExporter;

        _appVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.2.0";
    }

    /// <summary>
    /// 窗口打开时调用：从系统状态和配置加载当前值。
    /// </summary>
    [RelayCommand]
    public async Task LoadAsync()
    {
        try
        {
            // 自启状态
            IsAutoStartEnabled = await _autoStart.IsEnabledAsync();

            // 日志级别
            var saved = await _configStore.LoadAsync<string>("LogLevel");
            SelectedLogLevel = saved ?? "Info";
        }
        catch
        {
            // 加载失败使用默认值
        }
    }

    /// <summary>
    /// 自启开关切换。
    /// </summary>
    partial void OnIsAutoStartEnabledChanged(bool value)
    {
        _ = ApplyAutoStartAsync(value);
    }

    private async Task ApplyAutoStartAsync(bool enable)
    {
        try
        {
            if (enable)
                await _autoStart.EnableAsync();
            else
                await _autoStart.DisableAsync();
        }
        catch
        {
            // 失败时回弹开关状态
            IsAutoStartEnabled = !enable;
        }
    }

    /// <summary>
    /// 日志级别切换：立即保存到配置。
    /// 注意：运行时切换 Serilog 最小级别需要 LoggingLevelSwitch，
    /// 此处存储配置并在下次启动时应用。
    /// </summary>
    partial void OnSelectedLogLevelChanged(string value)
    {
        _ = _configStore.SaveAsync("LogLevel", value);
    }

    /// <summary>
    /// 一键诊断导出。
    /// </summary>
    [RelayCommand]
    public async Task ExportDiagnosticsAsync()
    {
        if (IsExporting) return;

        IsExporting = true;
        ExportStatus = "正在导出...";

        try
        {
            var zipPath = await _diagnosticExporter.ExportAsync();
            ExportStatus = $"已导出到：{zipPath}";
        }
        catch (Exception ex)
        {
            ExportStatus = $"导出失败：{ex.Message}";
        }
        finally
        {
            IsExporting = false;
        }
    }
}
