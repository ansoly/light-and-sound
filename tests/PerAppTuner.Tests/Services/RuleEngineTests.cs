using FluentAssertions;
using Moq;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Events;
using PerAppTuner.Core.Models;
using PerAppTuner.Core.Services;

namespace PerAppTuner.Tests.Services;

/// <summary>
/// RuleEngine 单元测试。
/// 使用 Moq mock 所有外部依赖，覆盖启动/停止、匹配、去重、暂停、手动触发。
/// </summary>
public class RuleEngineTests
{
    private readonly Mock<IAudioController> _audioMock = new();
    private readonly Mock<IDisplayController> _displayMock = new();
    private readonly Mock<IConfigStore> _configMock = new();
    private readonly Mock<IProcessMonitor> _processMock = new();

    private RuleEngine CreateEngine()
    {
        var engine = new RuleEngine(
            _audioMock.Object,
            _displayMock.Object,
            _configMock.Object,
            _processMock.Object);
        return engine;
    }

    private static Rule CreateRule(string name = "Test", string processName = "test.exe") => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Enabled = true,
        Match = new MatchCondition { Value = processName },
        OnStart = new RuleAction
        {
            Audio = new AudioAction { DeviceId = "speakers_01" },
            Brightness = new BrightnessAction { Percent = 75 }
        }
    };

    // ────────── Start ──────────

    [Fact]
    public async Task Given_RulesInConfig_When_Start_Then_SubscribesAndStartsMonitor()
    {
        var rules = new List<Rule> { CreateRule() };
        _configMock.Setup(c => c.LoadAsync<List<Rule>>("Rules", It.IsAny<CancellationToken>()))
            .ReturnsAsync(rules);

        var engine = CreateEngine();
        engine.Start();

        // 验证订阅了事件
        _processMock.VerifyAdd(p => p.ProcessStarted += It.IsAny<EventHandler<ProcessEventArgs>>(), Times.Once);
        _processMock.VerifyAdd(p => p.ProcessStopped += It.IsAny<EventHandler<ProcessEventArgs>>(), Times.Once);
        _processMock.Verify(p => p.Start(), Times.Once);
    }

    [Fact]
    public async Task Given_NoConfig_When_Start_Then_StillStartsMonitor()
    {
        _configMock.Setup(c => c.LoadAsync<List<Rule>>("Rules", It.IsAny<CancellationToken>()))
            .ReturnsAsync((List<Rule>?)null);

        var engine = CreateEngine();
        engine.Start();

        _processMock.Verify(p => p.Start(), Times.Once);
        engine.GetActiveRules().Should().BeEmpty();
    }

    // ────────── Stop ──────────

    [Fact]
    public async Task Given_StartedEngine_When_Stop_Then_UnsubscribesAndStops()
    {
        _configMock.Setup(c => c.LoadAsync<List<Rule>>("Rules", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Rule>());

        var engine = CreateEngine();
        engine.Start();
        engine.Stop();

        _processMock.VerifyRemove(p => p.ProcessStarted -= It.IsAny<EventHandler<ProcessEventArgs>>(), Times.Once);
        _processMock.VerifyRemove(p => p.ProcessStopped -= It.IsAny<EventHandler<ProcessEventArgs>>(), Times.Once);
        _processMock.Verify(p => p.Stop(), Times.Once);
    }

    // ────────── 进程启动 → 规则匹配 (AC2) ──────────

    [Fact]
    public async Task Given_MatchingRule_When_ProcessStarted_Then_ActivatesRule()
    {
        var rule = CreateRule("Chrome Rule", "chrome.exe");
        _configMock.Setup(c => c.LoadAsync<List<Rule>>("Rules", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Rule> { rule });
        _audioMock.Setup(a => a.GetDefaultDeviceIdAsync(It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("original_device");
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MonitorInfo>());
        _audioMock.Setup(a => a.SetDefaultDeviceAsync(It.IsAny<string>(), It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var engine = CreateEngine();
        engine.Start();

        // 模拟进程启动
        _processMock.Raise(p => p.ProcessStarted += null,
            new ProcessEventArgs { ProcessName = "chrome.exe", ProcessId = 1234 });

        // 等待 300ms 稳定性延迟 + 动作执行
        await Task.Delay(500);

        engine.GetActiveRules().Should().ContainSingle(r => r.Id == rule.Id);
    }

    [Fact]
    public async Task Given_MatchingRuleCaseInsensitive_When_ProcessStarted_Then_Activates()
    {
        var rule = CreateRule("Chrome Rule", "Chrome.Exe");
        _configMock.Setup(c => c.LoadAsync<List<Rule>>("Rules", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Rule> { rule });
        _audioMock.Setup(a => a.GetDefaultDeviceIdAsync(It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("dev");
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MonitorInfo>());
        _audioMock.Setup(a => a.SetDefaultDeviceAsync(It.IsAny<string>(), It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var engine = CreateEngine();
        engine.Start();

        _processMock.Raise(p => p.ProcessStarted += null,
            new ProcessEventArgs { ProcessName = "chrome.exe", ProcessId = 5678 });

        await Task.Delay(500);

        engine.GetActiveRules().Should().HaveCount(1);
    }

    [Fact]
    public async Task Given_NoMatchingRule_When_ProcessStarted_Then_DoesNotActivate()
    {
        var rule = CreateRule("OnlyNotepad", "notepad.exe");
        _configMock.Setup(c => c.LoadAsync<List<Rule>>("Rules", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Rule> { rule });

        var engine = CreateEngine();
        engine.Start();

        _processMock.Raise(p => p.ProcessStarted += null,
            new ProcessEventArgs { ProcessName = "calc.exe", ProcessId = 1111 });

        await Task.Delay(500);

        engine.GetActiveRules().Should().BeEmpty();
    }

    [Fact]
    public async Task Given_DisabledRule_When_ProcessStarted_Then_DoesNotActivate()
    {
        var rule = CreateRule("Disabled Rule", "word.exe");
        rule.Enabled = false;
        _configMock.Setup(c => c.LoadAsync<List<Rule>>("Rules", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Rule> { rule });

        var engine = CreateEngine();
        engine.Start();

        _processMock.Raise(p => p.ProcessStarted += null,
            new ProcessEventArgs { ProcessName = "word.exe", ProcessId = 2222 });

        await Task.Delay(500);

        engine.GetActiveRules().Should().BeEmpty();
    }

    // ────────── 激活去重 (AC2: 同规则已激活不重复触发) ──────────

    [Fact]
    public async Task Given_AlreadyActiveRule_When_SameProcessStartsAgain_Then_DoesNotReactivate()
    {
        var rule = CreateRule("Dedup Rule", "music.exe");
        _configMock.Setup(c => c.LoadAsync<List<Rule>>("Rules", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Rule> { rule });
        _audioMock.Setup(a => a.GetDefaultDeviceIdAsync(It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("dev");
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MonitorInfo>());
        _audioMock.Setup(a => a.SetDefaultDeviceAsync(It.IsAny<string>(), It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var engine = CreateEngine();
        engine.Start();

        // 第一次启动
        _processMock.Raise(p => p.ProcessStarted += null,
            new ProcessEventArgs { ProcessName = "music.exe", ProcessId = 100 });
        await Task.Delay(500);

        // 同进程名第二个实例启动（模拟多窗口）
        _processMock.Raise(p => p.ProcessStarted += null,
            new ProcessEventArgs { ProcessName = "music.exe", ProcessId = 200 });
        await Task.Delay(500);

        engine.GetActiveRules().Should().ContainSingle(r => r.Id == rule.Id,
            "同规则已激活状态下不应重复触发 (AC2)");
    }

    // ────────── 暂停 (IsPaused) ──────────

    [Fact]
    public async Task Given_PausedEngine_When_ProcessStarted_Then_DoesNotActivate()
    {
        var rule = CreateRule("Paused Rule", "game.exe");
        _configMock.Setup(c => c.LoadAsync<List<Rule>>("Rules", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Rule> { rule });

        var engine = CreateEngine();
        engine.IsPaused = true;
        engine.Start();

        _processMock.Raise(p => p.ProcessStarted += null,
            new ProcessEventArgs { ProcessName = "game.exe", ProcessId = 3333 });

        await Task.Delay(500);

        engine.GetActiveRules().Should().BeEmpty();
    }

    [Fact]
    public async Task Given_ResumedEngine_When_ProcessStarted_Then_ActivatesNormally()
    {
        var rule = CreateRule("Resume Rule", "app.exe");
        _configMock.Setup(c => c.LoadAsync<List<Rule>>("Rules", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Rule> { rule });
        _audioMock.Setup(a => a.GetDefaultDeviceIdAsync(It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("dev");
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MonitorInfo>());
        _audioMock.Setup(a => a.SetDefaultDeviceAsync(It.IsAny<string>(), It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var engine = CreateEngine();
        engine.IsPaused = true;
        engine.Start();

        _processMock.Raise(p => p.ProcessStarted += null,
            new ProcessEventArgs { ProcessName = "app.exe", ProcessId = 100 });
        await Task.Delay(500);
        engine.GetActiveRules().Should().BeEmpty("暂停时不应激活");

        // 恢复暂停
        engine.IsPaused = false;
        _processMock.Raise(p => p.ProcessStarted += null,
            new ProcessEventArgs { ProcessName = "app.exe", ProcessId = 200 });
        await Task.Delay(500);
        engine.GetActiveRules().Should().ContainSingle("恢复后应正常激活");
    }

    // ────────── ManualTriggerAsync ──────────

    [Fact]
    public async Task Given_EnabledRule_When_ManualTrigger_Then_ReturnsTrueAndActivates()
    {
        var rule = CreateRule();
        _audioMock.Setup(a => a.GetDefaultDeviceIdAsync(It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("dev");
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MonitorInfo>());
        _audioMock.Setup(a => a.SetDefaultDeviceAsync(It.IsAny<string>(), It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var engine = CreateEngine();
        var result = await engine.ManualTriggerAsync(rule);

        result.Should().BeTrue();
        engine.GetActiveRules().Should().ContainSingle(r => r.Id == rule.Id);
    }

    [Fact]
    public async Task Given_DisabledRule_When_ManualTrigger_Then_ReturnsFalse()
    {
        var rule = CreateRule();
        rule.Enabled = false;

        var engine = CreateEngine();
        var result = await engine.ManualTriggerAsync(rule);

        result.Should().BeFalse();
        engine.GetActiveRules().Should().BeEmpty();
    }

    [Fact]
    public async Task Given_AlreadyActiveRule_When_ManualTrigger_Then_ReturnsFalse()
    {
        var rule = CreateRule();
        _audioMock.Setup(a => a.GetDefaultDeviceIdAsync(It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("dev");
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MonitorInfo>());
        _audioMock.Setup(a => a.SetDefaultDeviceAsync(It.IsAny<string>(), It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var engine = CreateEngine();

        await engine.ManualTriggerAsync(rule);
        var result2 = await engine.ManualTriggerAsync(rule);

        result2.Should().BeFalse("已激活的规则不应重复触发");
    }

    [Fact]
    public async Task Given_PausedEngine_When_ManualTrigger_Then_ReturnsFalse()
    {
        var rule = CreateRule();
        var engine = CreateEngine();
        engine.IsPaused = true;

        var result = await engine.ManualTriggerAsync(rule);

        result.Should().BeFalse();
    }

    // ────────── RestoreDefaultsAsync ──────────

    [Fact]
    public async Task Given_Engine_When_RestoreDefaults_Then_CallsBothControllers()
    {
        _audioMock.Setup(a => a.RestoreDefaultAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _displayMock.Setup(d => d.RestoreDefaultAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var engine = CreateEngine();
        await engine.RestoreDefaultsAsync();

        _audioMock.Verify(a => a.RestoreDefaultAsync(It.IsAny<CancellationToken>()), Times.Once);
        _displayMock.Verify(d => d.RestoreDefaultAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // ────────── Dispose ──────────

    [Fact]
    public async Task Given_StartedEngine_When_Dispose_Then_Stops()
    {
        _configMock.Setup(c => c.LoadAsync<List<Rule>>("Rules", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Rule>());

        var engine = CreateEngine();
        engine.Start();
        engine.Dispose();

        _processMock.Verify(p => p.Stop(), Times.Once);
    }

    // ────────── 进程退出 ──────────

    [Fact]
    public async Task Given_ActiveRule_When_ProcessExits_Then_Deactivates()
    {
        var rule = CreateRule("ExitRule", "notepad.exe");
        _configMock.Setup(c => c.LoadAsync<List<Rule>>("Rules", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Rule> { rule });
        _audioMock.Setup(a => a.GetDefaultDeviceIdAsync(It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("original_device");
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MonitorInfo>());
        _audioMock.Setup(a => a.SetDefaultDeviceAsync(It.IsAny<string>(), It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var engine = CreateEngine();
        engine.Start();

        // 启动
        _processMock.Raise(p => p.ProcessStarted += null,
            new ProcessEventArgs { ProcessName = "notepad.exe", ProcessId = 500 });
        await Task.Delay(500);

        engine.GetActiveRules().Should().ContainSingle();

        // 退出
        _processMock.Raise(p => p.ProcessStopped += null,
            new ProcessEventArgs { ProcessName = "notepad.exe", ProcessId = 500 });
        await Task.Delay(100);

        engine.GetActiveRules().Should().BeEmpty("进程退出后应取消激活");
    }
}
