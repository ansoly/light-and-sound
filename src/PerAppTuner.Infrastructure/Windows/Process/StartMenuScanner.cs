using System.IO;

namespace PerAppTuner.Infrastructure.Windows.Process;

/// <summary>
/// 扫描开始菜单快捷方式，提取可执行文件信息。
/// PRD F5: 应用选择器数据源之一。
/// </summary>
public static class StartMenuScanner
{
    /// <summary>
    /// 快捷方式条目。
    /// </summary>
    public sealed class ShortcutEntry
    {
        public string Name { get; init; } = string.Empty;
        public string ExePath { get; init; } = string.Empty;
        public string ProcessName { get; init; } = string.Empty;
    }

    /// <summary>
    /// 扫描所有用户的开始菜单快捷方式。
    /// </summary>
    public static List<ShortcutEntry> ScanAll()
    {
        var entries = new List<ShortcutEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 当前用户开始菜单
        var userStartMenu = Environment.GetFolderPath(Environment.SpecialFolder.StartMenu);
        ScanDirectory(userStartMenu, entries, seen);

        // 公共开始菜单
        var commonStartMenu = Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu);
        ScanDirectory(commonStartMenu, entries, seen);

        return entries;
    }

    private static void ScanDirectory(string path, List<ShortcutEntry> entries, HashSet<string> seen)
    {
        if (!Directory.Exists(path))
            return;

        try
        {
            foreach (var file in Directory.EnumerateFiles(path, "*.lnk", SearchOption.AllDirectories))
            {
                try
                {
                    var entry = ParseShortcut(file);
                    if (entry != null && seen.Add(entry.ProcessName))
                    {
                        entries.Add(entry);
                    }
                }
                catch
                {
                    // 单条快捷方式解析失败不中断整体扫描
                }
            }
        }
        catch
        {
            // 目录无法访问时跳过
        }
    }

    private static ShortcutEntry? ParseShortcut(string lnkPath)
    {
        // 使用 COM ShellLink 解析 .lnk
        Type? shellLinkType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellLinkType == null)
            return null;

        dynamic? shell = null;
        try
        {
            shell = Activator.CreateInstance(shellLinkType);
            if (shell == null) return null;

            var shortcut = shell.CreateShortcut(lnkPath);
            var targetPath = (string?)shortcut.TargetPath;
            var name = Path.GetFileNameWithoutExtension(lnkPath);

            if (string.IsNullOrEmpty(targetPath) || !targetPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                return null;

            return new ShortcutEntry
            {
                Name = name,
                ExePath = targetPath,
                ProcessName = Path.GetFileName(targetPath)
            };
        }
        catch
        {
            return null;
        }
        finally
        {
            if (shell != null)
                System.Runtime.InteropServices.Marshal.ReleaseComObject(shell);
        }
    }
}
