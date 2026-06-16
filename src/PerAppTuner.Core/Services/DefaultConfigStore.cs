using System.Text.Json;
using System.Text.Json.Serialization;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Models;
using Serilog;

namespace PerAppTuner.Core.Services;

/// <summary>
/// 基于 System.Text.Json 源生成的配置持久化。
/// 数据保存到 %AppData%/PerAppTuner/config.json。
/// AD-05: 规则数据明文存储，敏感字段由 DpapiProtectedStore 透明加密。
/// </summary>
public sealed class DefaultConfigStore : IConfigStore
{
    private static readonly string DefaultAppDataPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "PerAppTuner");

    private readonly string _appDataPath;
    private readonly string _configPath;

    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly SemaphoreSlim _lock = new(1, 1);

    private ConfigRoot? _cached;

    /// <summary>
    /// 无参构造函数：使用 %AppData%/PerAppTuner 作为数据目录。
    /// </summary>
    public DefaultConfigStore()
    {
        _appDataPath = DefaultAppDataPath;
        _configPath = Path.Combine(_appDataPath, "config.json");
    }

    /// <summary>
    /// 测试用构造函数：使用自定义数据目录。
    /// </summary>
    internal DefaultConfigStore(string basePath)
    {
        _appDataPath = basePath;
        _configPath = Path.Combine(_appDataPath, "config.json");
    }

    public async Task<T?> LoadAsync<T>(string key, CancellationToken ct = default)
    {
        var root = await GetRootAsync(ct);

        var prop = typeof(ConfigRoot).GetProperty(key);
        if (prop == null)
            return default;

        var value = prop.GetValue(root);
        return value is T t ? t : default;
    }

    public async Task SaveAsync<T>(string key, T value, CancellationToken ct = default)
    {
        var root = await GetRootAsync(ct);

        var prop = typeof(ConfigRoot).GetProperty(key)
            ?? throw new InvalidOperationException($"Unknown config key: {key}");

        prop.SetValue(root, value);

        await PersistAsync(root, ct);
    }

    public string GetAppDataPath() => _appDataPath;

    private async Task<ConfigRoot> GetRootAsync(CancellationToken ct)
    {
        if (_cached != null)
            return _cached;

        await _lock.WaitAsync(ct);
        try
        {
            if (_cached != null)
                return _cached;

            Directory.CreateDirectory(_appDataPath);

            if (File.Exists(_configPath))
            {
                var json = await File.ReadAllTextAsync(_configPath, ct);
                _cached = JsonSerializer.Deserialize<ConfigRoot>(json, _jsonOptions)
                    ?? new ConfigRoot();

                // 检测重复 rule ID：log warning 并只保留第一条
                DeduplicateRules(_cached);
            }
            else
            {
                _cached = new ConfigRoot();
            }

            return _cached;
        }
        catch (JsonException)
        {
            // 配置文件损坏，用默认值
            _cached = new ConfigRoot();
            return _cached;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task PersistAsync(ConfigRoot root, CancellationToken ct)
    {
        _cached = root;

        Directory.CreateDirectory(_appDataPath);
        var json = JsonSerializer.Serialize(root, _jsonOptions);

        // 原子写入：先写临时文件再重命名
        var tempPath = _configPath + ".tmp";
        await File.WriteAllTextAsync(tempPath, json, ct);
        File.Move(tempPath, _configPath, overwrite: true);
    }

    private static void DeduplicateRules(ConfigRoot root)
    {
        var seen = new HashSet<Guid>();
        var deduped = new List<Rule>();
        foreach (var rule in root.Rules)
        {
            if (seen.Add(rule.Id))
            {
                deduped.Add(rule);
            }
            else
            {
                Serilog.Log.Warning("Duplicate rule ID {RuleId} '{RuleName}' skipped during config load",
                    rule.Id, rule.Name);
            }
        }
        root.Rules = deduped;
    }
}

/// <summary>
/// 配置文件根对象。每个属性对应一个可独立读写的配置域。
/// </summary>
public sealed class ConfigRoot
{
    /// <summary>规则列表。</summary>
    public List<Rule> Rules { get; set; } = [];

    /// <summary>音频默认配置。</summary>
    public AudioConfig? AudioDefault { get; set; }

    /// <summary>亮度默认配置列表。</summary>
    public List<BrightnessConfig> BrightnessDefaults { get; set; } = [];

    /// <summary>快捷键绑定列表。</summary>
    public List<HotkeyBinding> HotkeyBindings { get; set; } = [];

    /// <summary>是否已完成首次启动引导。</summary>
    public bool FirstRunComplete { get; set; }

    /// <summary>规则暂停状态。</summary>
    public bool RulesPaused { get; set; }

    /// <summary>日志级别（Info / Debug）。</summary>
    public string LogLevel { get; set; } = "Info";
}
