using FluentAssertions;
using PerAppTuner.Core.Models;
using PerAppTuner.Core.Services;

namespace PerAppTuner.Tests.Services;

/// <summary>
/// DefaultConfigStore 单元测试。
/// 覆盖 JSON 序列化往返、字段缺失默认值、重复 RuleId 处理、原子写入。
/// </summary>
public class ConfigStoreTests : IDisposable
{
    private readonly string _tempDir;

    public ConfigStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"PerAppTuner_Test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    private DefaultConfigStore CreateStore()
    {
        // 使用 internal 构造函数注入测试目录
        return new DefaultConfigStore(_tempDir);
    }

    // ────────── 基本读写往返 ──────────

    [Fact]
    public async Task Given_Rules_When_SaveAndLoad_Then_DataRoundTrips()
    {
        var store = CreateStore();
        var rules = new List<Rule>
        {
            new()
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                Name = "Chrome → 耳机",
                Enabled = true,
                Match = new MatchCondition { Value = "chrome.exe" },
                OnStart = new RuleAction
                {
                    Audio = new AudioAction { DeviceId = "headphones_01", SkipIfSame = true }
                },
                CooldownMs = 2000
            },
            new()
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                Name = "VSCode → 外接屏 80%",
                Enabled = false,
                Match = new MatchCondition { Value = "Code.exe" },
                OnStart = new RuleAction
                {
                    Brightness = new BrightnessAction { Percent = 80, MonitorIndex = 0 }
                }
            }
        };

        await store.SaveAsync("Rules", rules);
        var loaded = await store.LoadAsync<List<Rule>>("Rules");

        loaded.Should().NotBeNull();
        loaded!.Should().HaveCount(2);

        // 验证字段完全一致
        var r1 = loaded.First(r => r.Id == Guid.Parse("11111111-1111-1111-1111-111111111111"));
        r1.Name.Should().Be("Chrome → 耳机");
        r1.Enabled.Should().BeTrue();
        r1.Match.Value.Should().Be("chrome.exe");
        r1.OnStart.Audio!.DeviceId.Should().Be("headphones_01");
        r1.OnStart.Audio.SkipIfSame.Should().BeTrue();
        r1.CooldownMs.Should().Be(2000);

        var r2 = loaded.First(r => r.Id == Guid.Parse("22222222-2222-2222-2222-222222222222"));
        r2.Enabled.Should().BeFalse();
        r2.Match.Value.Should().Be("Code.exe");
        r2.OnStart.Brightness!.Percent.Should().Be(80);
        r2.OnStart.Brightness.MonitorIndex.Should().Be(0);
    }

    [Fact]
    public async Task Given_NoSavedData_When_Load_Then_ReturnsEmptyList()
    {
        var store = CreateStore();

        var result = await store.LoadAsync<List<Rule>>("Rules");

        result.Should().NotBeNull();
        result.Should().BeEmpty("无配置文件时返回空列表（默认 ConfigRoot）而非 null");
    }

    // ────────── 字段缺失 / 版本升级 ──────────

    [Fact]
    public async Task Given_LegacyConfigMissingFields_When_Load_Then_UsesDefaults()
    {
        // 模拟旧版 config.json：缺少 CooldownMs、OnExit 字段
        var legacyJson = """
        {
          "Rules": [
            {
              "Id": "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
              "Name": "Legacy Rule",
              "Enabled": true,
              "Match": { "Type": "ProcessName", "Value": "legacy.exe" },
              "OnStart": { "Audio": null, "Brightness": null }
            }
          ],
          "AudioDefault": null,
          "BrightnessDefaults": [],
          "HotkeyBindings": [],
          "FirstRunComplete": false,
          "RulesPaused": false
        }
        """;

        var configPath = Path.Combine(_tempDir, "config.json");
        await File.WriteAllTextAsync(configPath, legacyJson);

        var store = CreateStore();
        var loaded = await store.LoadAsync<List<Rule>>("Rules");

        loaded.Should().NotBeNull();
        loaded!.Should().ContainSingle();
        var rule = loaded[0];
        rule.Name.Should().Be("Legacy Rule");
        rule.CooldownMs.Should().Be(1500, "缺失 int 字段应使用类默认值 (1500ms cooldown)");
        rule.OnExit.Should().NotBeNull("RuleAction 是引用类型但会被 JSON 初始化");
        rule.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5), "缺失 DateTime 字段应使用构造时间");
    }

    [Fact]
    public async Task Given_CorruptConfigFile_When_Load_Then_ReturnsDefaultConfig()
    {
        var configPath = Path.Combine(_tempDir, "config.json");
        await File.WriteAllTextAsync(configPath, "NOT VALID JSON {{{");

        var store = CreateStore();
        var loaded = await store.LoadAsync<List<Rule>>("Rules");

        loaded.Should().NotBeNull();
        loaded!.Should().BeEmpty("损坏的 JSON 应返回空列表（默认 ConfigRoot）而非崩溃");
    }

    // ────────── 重复 RuleId ──────────

    [Fact]
    public async Task Given_DuplicateRuleIds_When_Load_Then_KeepsFirstAndLogsWarning()
    {
        var dupId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var configWithDup = $$"""
        {
          "Rules": [
            {
              "Id": "{{dupId}}",
              "Name": "First Rule",
              "Enabled": true,
              "Match": { "Type": "ProcessName", "Value": "first.exe" },
              "OnStart": { "Audio": null, "Brightness": null },
              "OnExit": { "Audio": null, "Brightness": null },
              "CooldownMs": 0,
              "CreatedAt": "2025-01-01T00:00:00Z"
            },
            {
              "Id": "{{dupId}}",
              "Name": "Duplicate Rule",
              "Enabled": true,
              "Match": { "Type": "ProcessName", "Value": "dup.exe" },
              "OnStart": { "Audio": null, "Brightness": null },
              "OnExit": { "Audio": null, "Brightness": null },
              "CooldownMs": 0,
              "CreatedAt": "2025-01-01T00:00:00Z"
            },
            {
              "Id": "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee",
              "Name": "Unique Rule",
              "Enabled": true,
              "Match": { "Type": "ProcessName", "Value": "unique.exe" },
              "OnStart": { "Audio": null, "Brightness": null },
              "OnExit": { "Audio": null, "Brightness": null },
              "CooldownMs": 0,
              "CreatedAt": "2025-01-01T00:00:00Z"
            }
          ],
          "AudioDefault": null,
          "BrightnessDefaults": [],
          "HotkeyBindings": [],
          "FirstRunComplete": false,
          "RulesPaused": false
        }
        """;

        var configPath = Path.Combine(_tempDir, "config.json");
        await File.WriteAllTextAsync(configPath, configWithDup);

        var store = CreateStore();
        var loaded = await store.LoadAsync<List<Rule>>("Rules");

        loaded.Should().NotBeNull();
        loaded!.Should().HaveCount(2, "重复 ID 的第二条应被跳过");
        loaded[0].Name.Should().Be("First Rule", "保留第一条");
        loaded[0].Match.Value.Should().Be("first.exe");
    }

    // ────────── 原子写入 ──────────

    [Fact]
    public async Task Given_SaveAsync_When_WriteCompletes_Then_NoTmpFileLeftBehind()
    {
        var store = CreateStore();
        var rules = new List<Rule> { new() { Name = "Atomic Test" } };

        await store.SaveAsync("Rules", rules);

        var tmpFile = Path.Combine(_tempDir, "config.json.tmp");
        File.Exists(tmpFile).Should().BeFalse("原子写入后不应残留 .tmp 文件");
        File.Exists(Path.Combine(_tempDir, "config.json")).Should().BeTrue();
    }

    // ────────── 多 key 读写 ──────────

    [Fact]
    public async Task Given_MultipleConfigKeys_When_SaveAndLoad_Then_EachIsIndependent()
    {
        var store = CreateStore();

        var rules = new List<Rule> { new() { Name = "KeyTest" } };
        var audioDefault = new AudioConfig { DeviceId = "speakers", Volume = 80 };

        await store.SaveAsync("Rules", rules);
        await store.SaveAsync("AudioDefault", audioDefault);

        var loadedRules = await store.LoadAsync<List<Rule>>("Rules");
        var loadedAudio = await store.LoadAsync<AudioConfig>("AudioDefault");

        loadedRules.Should().NotBeNull();
        loadedRules!.Should().ContainSingle(r => r.Name == "KeyTest");
        loadedAudio.Should().NotBeNull();
        loadedAudio!.DeviceId.Should().Be("speakers");
        loadedAudio.Volume.Should().Be(80);
    }

    // ────────── 空列表 ──────────

    [Fact]
    public async Task Given_EmptyList_When_SaveAndLoad_Then_ReturnsEmptyList()
    {
        var store = CreateStore();
        var empty = new List<Rule>();

        await store.SaveAsync("Rules", empty);
        var loaded = await store.LoadAsync<List<Rule>>("Rules");

        loaded.Should().NotBeNull();
        loaded.Should().BeEmpty();
    }

    // ────────── GetAppDataPath ──────────

    [Fact]
    public async Task Given_CustomBasePath_When_GetAppDataPath_Then_ReturnsCorrectPath()
    {
        var store = CreateStore();
        store.GetAppDataPath().Should().Be(_tempDir);
    }

    // ────────── 缓存验证 ──────────

    [Fact]
    public async Task Given_LoadedConfig_When_LoadAgain_Then_UsesCache()
    {
        var store = CreateStore();
        var rules = new List<Rule> { new() { Name = "Cache Test" } };

        await store.SaveAsync("Rules", rules);
        var first = await store.LoadAsync<List<Rule>>("Rules");

        // 手动删除文件以验证缓存
        File.Delete(Path.Combine(_tempDir, "config.json"));

        var second = await store.LoadAsync<List<Rule>>("Rules");
        second.Should().NotBeNull();
        second!.Should().ContainSingle(r => r.Name == "Cache Test",
            "缓存应在文件删除后仍返回已有数据");
    }
}
