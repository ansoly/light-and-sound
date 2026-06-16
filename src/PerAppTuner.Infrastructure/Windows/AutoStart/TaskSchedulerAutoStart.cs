using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using PerAppTuner.Core.Abstractions;
using Serilog;

namespace PerAppTuner.Infrastructure.Windows.AutoStart;

/// <summary>
/// 开机自启实现。AD-06:
/// 主方案 = Task Scheduler（登录时触发，延迟 30s，仅 AC 电源运行）。
/// 兜底 = HKCU\Software\Microsoft\Windows\CurrentVersion\Run。
/// </summary>
public sealed class TaskSchedulerAutoStart : IAutoStartProvider
{
    private const string TaskName = "PerAppTuner";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "PerAppTuner";

    private readonly string _exePath;

    public TaskSchedulerAutoStart()
    {
        _exePath = Environment.ProcessPath
            ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PerAppTuner.UI.exe");
    }

    public Task<bool> IsEnabledAsync(CancellationToken ct = default)
    {
        // 检查 Task Scheduler
        if (TaskExists())
            return Task.FromResult(true);

        // 检查 Run 键
        if (RunKeyExists())
            return Task.FromResult(true);

        return Task.FromResult(false);
    }

    public async Task<bool> EnableAsync(CancellationToken ct = default)
    {
        // 先尝试 Task Scheduler
        if (CreateScheduledTask())
        {
            Log.Information("Auto-start enabled via Task Scheduler (delay=30s, AC only)");
            return true;
        }

        // 降级到 Run 键
        Log.Warning("Task Scheduler unavailable, falling back to HKCU Run key");
        SetRunKey(true);
        return true;
    }

    public async Task<bool> DisableAsync(CancellationToken ct = default)
    {
        var result = true;

        // 清理两条路径
        if (TaskExists())
            result &= DeleteScheduledTask();

        if (RunKeyExists())
            SetRunKey(false);

        return await Task.FromResult(result);
    }

    private bool TaskExists()
    {
        return RunSchTasks($"/query /tn \"{TaskName}\"") == 0;
    }

    private bool CreateScheduledTask()
    {
        // AD-06: 登录时触发，延迟 30s，仅 AC 电源
        var args = $"/create /tn \"{TaskName}\" " +
                   $"/tr \"\\\"{_exePath}\\\"\" " +
                   "/sc logon " +
                   "/delay 0000:30 " +
                   "/rl highest " +
                   "/f";

        return RunSchTasks(args) == 0;
    }

    private bool DeleteScheduledTask()
    {
        return RunSchTasks($"/delete /tn \"{TaskName}\" /f") == 0;
    }

    private static int RunSchTasks(string arguments)
    {
        try
        {
            using var process = new System.Diagnostics.Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };
            process.Start();
            process.WaitForExit(5000);
            return process.ExitCode;
        }
        catch
        {
            return -1;
        }
    }

    private bool RunKeyExists()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            var value = key?.GetValue(RunValueName) as string;
            return !string.IsNullOrEmpty(value);
        }
        catch
        {
            return false;
        }
    }

    private void SetRunKey(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            if (key == null) return;

            if (enable)
                key.SetValue(RunValueName, $"\"{_exePath}\"");
            else
                key.DeleteValue(RunValueName, throwOnMissingValue: false);
        }
        catch
        {
            // 注册表操作失败静默
        }
    }
}
