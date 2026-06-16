using System.Diagnostics;
using System.IO;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Services;
using PerAppTuner.Infrastructure.Windows.Audio;
using PerAppTuner.Infrastructure.Windows.AutoStart;
using PerAppTuner.Infrastructure.Windows.Display;
using PerAppTuner.Infrastructure.Windows.Hotkey;
using PerAppTuner.Infrastructure.Windows.Persistence;
using PerAppTuner.Infrastructure.Windows.Process;
using PerAppTuner.UI.Services;
using PerAppTuner.UI.ViewModels;

namespace PerAppTuner.UI;

public static class Program
{
    private static readonly string AppDataPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "PerAppTuner");

    private static readonly string LogPath = Path.Combine(AppDataPath, "logs", "app-.log");

    [STAThread]
    public static int Main(string[] args)
    {
        // AD-08: Main 第一行初始化 Serilog
        Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                path: LogPath,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        try
        {
            var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0";
            Log.Information("PerAppTuner v{Version} starting", version);

            // AD-09: 单实例保护
            var singleInstance = new SingleInstanceManager(version);
            if (!singleInstance.TryStart())
            {
                Log.Information("Another instance is already running. Exiting.");
                return 0;
            }

            // AD-07: Generic Host 引导
            var host = Host.CreateDefaultBuilder(args)
                .UseSerilog()
                .ConfigureServices((context, services) =>
                {
                    // ───── 单实例 ─────
                    services.AddSingleton(singleInstance);
                    services.AddSingleton<CompositionRoot>();

                    // ───── Core 层服务 ─────
                    // AD-05: DPAPI 加密代理包裹 DefaultConfigStore（对内透明）
                    services.AddSingleton<IConfigStore>(_ =>
                        new DpapiProtectedStore(new DefaultConfigStore()));

                    services.AddSingleton<IRuleEngine, RuleEngine>();

                    // 音频服务内部组件
                    services.AddSingleton<NaudioDeviceEnumerator>();
                    services.AddSingleton<PolicyConfigAudioController>();
                    services.AddSingleton<IAudioController, CompositeAudioController>();

                    // 显示器服务内部组件
                    services.AddSingleton<DdcDisplayController>();
                    services.AddSingleton<GammaDisplayController>();
                    services.AddSingleton<BrightnessStateMachine>();
                    services.AddSingleton<IDisplayController, CompositeDisplayController>();

                    // 进程监测工厂
                    services.AddSingleton<IProcessMonitor>(_ =>
                        ProcessMonitorFactory.Create().Monitor);

                    services.AddSingleton<IHotkeyService, User32HotkeyService>();
                    services.AddSingleton<IAutoStartProvider, TaskSchedulerAutoStart>();

                    // ───── UI 层服务 ─────
                    services.AddSingleton<TrayIconService>();
                    services.AddSingleton<FlyoutService>();
                    services.AddSingleton<QuickFlyoutViewModel>();
                    services.AddSingleton<DiagnosticExporter>();
                    services.AddSingleton<DisplayHotplugHandler>();
                    services.AddSingleton<AudioDeviceNotifier>();
                    services.AddSingleton<PowerStateHandler>();

                    // ───── ViewModel（瞬态 — 每次打开新窗口创建）─────
                    services.AddTransient<MainViewModel>();
                    services.AddTransient<SettingsViewModel>();
                    services.AddTransient<HotkeySettingsViewModel>();
                    services.AddTransient<FirstRunGuideViewModel>();
                    services.AddTransient<RuleEditorViewModel>();
                })
                .Build();

            var app = new App();
            app.InitializeComponent();
            app.SetHost(host);
            app.SetSingleInstanceManager(singleInstance);

            // AD-10: 设置进程优先级为 BelowNormal，降低后台资源占用
            try
            {
                Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
                Log.Debug("Process priority set to BelowNormal");
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to set process priority");
            }

            var exitCode = app.Run();

            Log.Information("PerAppTuner shutting down, exit code {ExitCode}", exitCode);
            return exitCode;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Fatal error during startup");
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}
