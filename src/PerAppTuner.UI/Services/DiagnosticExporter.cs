using System.IO;
using System.IO.Compression;
using System.Text.Json;
using PerAppTuner.Core.Abstractions;

namespace PerAppTuner.UI.Services;

/// <summary>
/// 诊断数据导出：打包日志 + 脱敏配置文件为 ZIP。
/// PRD F8: 一键导出 zip 用于反馈。
/// </summary>
public sealed class DiagnosticExporter
{
    private readonly IConfigStore _configStore;

    public DiagnosticExporter(IConfigStore configStore)
    {
        _configStore = configStore;
    }

    /// <summary>
    /// 导出诊断 ZIP 到桌面。
    /// </summary>
    /// <returns>ZIP 文件路径。</returns>
    public async Task<string> ExportAsync(CancellationToken ct = default)
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        var zipName = $"PerAppTuner-diag-{DateTime.Now:yyyyMMdd-HHmmss}.zip";
        var zipPath = Path.Combine(desktop, zipName);

        var appDataPath = _configStore.GetAppDataPath();
        var logsPath = Path.Combine(appDataPath, "logs");

        using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create);

        // 1. 打包日志文件
        if (Directory.Exists(logsPath))
        {
            foreach (var logFile in Directory.EnumerateFiles(logsPath, "*.log"))
            {
                zip.CreateEntryFromFile(logFile, $"logs/{Path.GetFileName(logFile)}");
            }
        }

        // 2. 打包脱敏配置文件
        var configPath = Path.Combine(appDataPath, "config.json");
        if (File.Exists(configPath))
        {
            var sanitized = await SanitizeConfigAsync(configPath, ct);
            var entry = zip.CreateEntry("config-sanitized.json");
            using var writer = new StreamWriter(entry.Open());
            await writer.WriteAsync(sanitized);
        }

        // 3. 系统信息
        var sysInfo = GenerateSystemInfo();
        var sysEntry = zip.CreateEntry("system-info.txt");
        using (var writer = new StreamWriter(sysEntry.Open()))
        {
            await writer.WriteAsync(sysInfo);
        }

        await Task.CompletedTask;
        return zipPath;
    }

    /// <summary>
    /// 加载配置文件并脱敏：以 _encrypted 结尾的字段替换为 ***。
    /// </summary>
    private static async Task<string> SanitizeConfigAsync(string configPath, CancellationToken ct)
    {
        try
        {
            var json = await File.ReadAllTextAsync(configPath, ct);
            using var doc = JsonDocument.Parse(json);

            var sanitized = SanitizeElement(doc.RootElement);
            return JsonSerializer.Serialize(sanitized, new JsonSerializerOptions { WriteIndented = true });
        }
        catch
        {
            return "// 配置文件读取失败或为空";
        }
    }

    private static object SanitizeElement(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => SanitizeObject(element),
            JsonValueKind.Array => element.EnumerateArray().Select(SanitizeElement).ToList(),
            _ => element.Clone()
        };
    }

    private static Dictionary<string, object> SanitizeObject(JsonElement obj)
    {
        var result = new Dictionary<string, object>();
        foreach (var prop in obj.EnumerateObject())
        {
            if (prop.Name.EndsWith("_encrypted", StringComparison.OrdinalIgnoreCase))
                result[prop.Name] = "***";
            else
                result[prop.Name] = SanitizeElement(prop.Value);
        }
        return result;
    }

    private static string GenerateSystemInfo()
    {
        return $"OS: {Environment.OSVersion}\n"
            + $"64-bit: {Environment.Is64BitOperatingSystem}\n"
            + $"Processors: {Environment.ProcessorCount}\n"
            + $"CLR: {Environment.Version}\n"
            + $"WorkingSet: {Environment.WorkingSet / 1024 / 1024}MB\n"
            + $"AppData: {Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)}\n"
            + $"ExportTime: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n";
    }
}
