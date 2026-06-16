using System.Diagnostics;

namespace PerAppTuner.Infrastructure.Windows.Process;

/// <summary>
/// 应用选择器：聚合"运行中进程"和"开始菜单快捷方式"两个数据源。
/// PRD F5: 支持模糊搜索。
/// </summary>
public static class AppSelectorService
{
    /// <summary>
    /// 应用条目（供选择器下拉列表使用）。
    /// </summary>
    public sealed class AppEntry
    {
        public string DisplayName { get; init; } = string.Empty;
        public string ProcessName { get; init; } = string.Empty;
        public AppSource Source { get; init; }
    }

    public enum AppSource
    {
        RunningProcess,
        StartMenu
    }

    /// <summary>
    /// 获取所有可用应用（去重，按进程名）。
    /// </summary>
    public static List<AppEntry> GetAllApps()
    {
        var apps = new List<AppEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Source 1: 正在运行的进程
        foreach (var proc in System.Diagnostics.Process.GetProcesses())
        {
            try
            {
                var name = proc.ProcessName;
                if (string.IsNullOrEmpty(name)) continue;

                var processName = $"{name}.exe";
                if (seen.Add(processName))
                {
                    apps.Add(new AppEntry
                    {
                        DisplayName = proc.MainWindowTitle?.Length > 0
                            ? $"{name} — {proc.MainWindowTitle}"
                            : name,
                        ProcessName = processName,
                        Source = AppSource.RunningProcess
                    });
                }
            }
            catch
            {
                // 跳过无权限访问的进程
            }
        }

        // Source 2: 开始菜单快捷方式
        var shortcuts = StartMenuScanner.ScanAll();
        foreach (var sc in shortcuts)
        {
            if (seen.Add(sc.ProcessName))
            {
                apps.Add(new AppEntry
                {
                    DisplayName = sc.Name,
                    ProcessName = sc.ProcessName,
                    Source = AppSource.StartMenu
                });
            }
        }

        return apps.OrderBy(a => a.DisplayName).ToList();
    }

    /// <summary>
    /// 模糊搜索：匹配 DisplayName 或 ProcessName。
    /// </summary>
    public static List<AppEntry> Search(string query)
    {
        var all = GetAllApps();
        if (string.IsNullOrWhiteSpace(query))
            return all;

        return all
            .Where(a =>
                a.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                a.ProcessName.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }
}
