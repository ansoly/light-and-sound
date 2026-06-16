using System.Windows;
using System.Windows.Interop;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Models;
using PerAppTuner.Infrastructure.Windows.Audio;
using PerAppTuner.Infrastructure.Windows.Hotkey;
using PerAppTuner.UI.Services;
using PerAppTuner.UI.ViewModels;
using PerAppTuner.UI.Views;

namespace PerAppTuner.UI;

public partial class App : System.Windows.Application
{
    private IHost? _host;
    private SingleInstanceManager? _singleInstanceManager;
    private MainWindow? _mainWindow;

    public void SetHost(IHost host)
    {
        _host = host;
    }

    public void SetSingleInstanceManager(SingleInstanceManager manager)
    {
        _singleInstanceManager = manager;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (_host == null)
            throw new InvalidOperationException("Host not set before OnStartup");

        var compositionRoot = _host.Services.GetRequiredService<CompositionRoot>();

        // 创建主窗口（初始隐藏，托盘操作为主入口）
        var mainViewModel = _host.Services.GetRequiredService<MainViewModel>();
        _mainWindow = new MainWindow { DataContext = mainViewModel };
        MainWindow = _mainWindow;

        // 强制创建 HWND：短暂显示后隐藏以触发 SourceInitialized
        _mainWindow.Show();
        _mainWindow.Hide();

        // 后台加载规则列表
        _ = mainViewModel.LoadRulesAsync();

        // 首次启动引导（PRD F10 / AC12）
        _ = ShowFirstRunGuideIfNeeded();

        // 设置提窗回调：单实例管道 + 托盘菜单共用
        compositionRoot.ShowMainWindowAction = () =>
        {
            _mainWindow.Dispatcher.Invoke(() =>
            {
                _mainWindow.Show();
                _mainWindow.WindowState = WindowState.Normal;
                _mainWindow.Activate();
            });
        };

        // ───── 绑定托盘事件 ─────
        var trayIcon = _host.Services.GetRequiredService<TrayIconService>();
        var flyoutService = _host.Services.GetRequiredService<FlyoutService>();
        var flyoutVm = _host.Services.GetRequiredService<QuickFlyoutViewModel>();

        trayIcon.LeftClick += () =>
        {
            flyoutService.ShowAsync(
                System.Windows.Forms.Cursor.Position.X,
                System.Windows.Forms.Cursor.Position.Y);
        };

        trayIcon.OpenMainWindowRequested += () =>
            compositionRoot.ShowMainWindow();

        // 托盘右键 → 设置 与 Flyout 设置按钮共用同一处理
        Action openSettings = () =>
        {
            var settingsVm = _host.Services.GetRequiredService<SettingsViewModel>();
            var settingsWindow = new SettingsWindow(settingsVm) { Owner = _mainWindow };
            settingsWindow.ShowDialog();
        };

        trayIcon.SettingsRequested += () => openSettings();
        flyoutVm.SettingsRequested += () => openSettings();

        trayIcon.ExitRequested += () =>
        {
            compositionRoot.Shutdown();
            Current.Shutdown();
        };

        // ───── 初始化 HWND 依赖服务（SourceInitialized 后 HWND 才可用）─────
        _mainWindow.SourceInitialized += async (_, _) =>
        {
            var hwnd = new WindowInteropHelper(_mainWindow).Handle;

            // 全局快捷键：初始化 + 注册默认绑定
            var hotkeyService = _host.Services.GetRequiredService<IHotkeyService>();
            if (hotkeyService is User32HotkeyService user32)
                user32.Initialize(hwnd);

            var configStore = _host.Services.GetRequiredService<IConfigStore>();
            var bindings = await configStore.LoadAsync<List<HotkeyBinding>>("HotkeyBindings")
                ?? HotkeySettingsViewModel.Defaults;
            foreach (var b in bindings)
                hotkeyService.Register(b);

            // 快捷键动作路由
            var flyoutService = _host.Services.GetRequiredService<FlyoutService>();
            var audioCtrl = _host.Services.GetRequiredService<IAudioController>();
            var displayCtrl = _host.Services.GetRequiredService<IDisplayController>();
            var ruleEngine = _host.Services.GetRequiredService<IRuleEngine>();

            hotkeyService.HotkeyPressed += async (_, actionId) =>
            {
                switch (actionId)
                {
                    case "toggle_audio_panel":
                    case "toggle_brightness_panel":
                        flyoutService.ShowAsync(
                            System.Windows.Forms.Cursor.Position.X,
                            System.Windows.Forms.Cursor.Position.Y);
                        break;
                    case "restore_default_audio":
                        await audioCtrl.RestoreDefaultAsync();
                        break;
                    case "restore_default_brightness":
                        await displayCtrl.RestoreDefaultAsync();
                        break;
                    case "pause_all_rules":
                        ruleEngine.IsPaused = !ruleEngine.IsPaused;
                        break;
                }
            };

            // 显示器热插拔监听
            var displayHotplug = _host.Services.GetRequiredService<DisplayHotplugHandler>();
            displayHotplug.Initialize(hwnd);

            // 启动音频设备热插拔监听 + 托盘通知
            var audioNotifier = _host.Services.GetRequiredService<AudioDeviceNotifier>();
            audioNotifier.DeviceRemoved += (deviceName, newDeviceName) =>
            {
                trayIcon.ShowBalloonTip("设备已拔出",
                    $"已切换至 {newDeviceName}",
                    System.Windows.Forms.ToolTipIcon.Info);
            };
            audioNotifier.Start();

            // 启动规则引擎（进程监测 + 自动切换）
            ruleEngine.Start();
        };

        // AD-09: 启动命名管道监听
        _singleInstanceManager?.StartListening(
            onShowMainWindow: () => compositionRoot.ShowMainWindow(),
            cancellationToken: compositionRoot.GetApplicationCancellationToken());
    }

    /// <summary>
    /// 首次启动时显示引导窗口。已完成引导则跳过。
    /// </summary>
    private async Task ShowFirstRunGuideIfNeeded()
    {
        if (_host == null) return;

        var configStore = _host.Services.GetRequiredService<IConfigStore>();
        var firstRunComplete = await configStore.LoadAsync<bool>("FirstRunComplete");

        if (firstRunComplete) return;

        var guideVm = _host.Services.GetRequiredService<FirstRunGuideViewModel>();
        var guideWindow = new FirstRunGuideWindow(guideVm) { Owner = _mainWindow };
        guideWindow.ShowDialog();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _host?.Dispose();
        base.OnExit(e);
    }
}
