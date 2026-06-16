using FluentAssertions;
using Moq;
using PerAppTuner.Core.Abstractions;
using PerAppTuner.Core.Models;
using PerAppTuner.Core.Services;

namespace PerAppTuner.Tests.Services;

/// <summary>
/// RuleEngine 对外部接口（IAudioController, IDisplayController）调用的行为验证。
/// 全部使用 Moq，可在无真实硬件的 CI 环境运行。
/// </summary>
public class RuleEngineActionTests
{
    private readonly Mock<IAudioController> _audioMock = new();
    private readonly Mock<IDisplayController> _displayMock = new();
    private readonly Mock<IConfigStore> _configMock = new();
    private readonly Mock<IProcessMonitor> _processMock = new();

    private RuleEngine CreateEngine()
        => new(_audioMock.Object, _displayMock.Object, _configMock.Object, _processMock.Object);

    private static Rule CreateRule(
        string? audioDeviceId = null,
        int brightnessPercent = -1,
        int monitorIndex = -1,
        bool skipIfSame = true) => new()
        {
            Id = Guid.NewGuid(),
            Name = "Test Rule",
            Enabled = true,
            Match = new MatchCondition { Value = "test.exe" },
            OnStart = new RuleAction
            {
                Audio = audioDeviceId != null
                    ? new AudioAction { DeviceId = audioDeviceId, SkipIfSame = skipIfSame }
                    : null,
                Brightness = brightnessPercent >= 0
                    ? new BrightnessAction { Percent = brightnessPercent, MonitorIndex = monitorIndex }
                    : null
            }
        };

    // ────────── 音频切换调用验证 ──────────

    [Fact]
    public async Task Given_RuleWithAudioAction_When_ManualTrigger_Then_CallsSetDefaultDevice()
    {
        var rule = CreateRule(audioDeviceId: "headphones_usb_01");
        _audioMock.Setup(a => a.GetDefaultDeviceIdAsync(It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("speakers_default");
        _audioMock.Setup(a => a.SetDefaultDeviceAsync(It.IsAny<string>(), It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MonitorInfo>());

        var engine = CreateEngine();
        await engine.ManualTriggerAsync(rule);

        _audioMock.Verify(a => a.SetDefaultDeviceAsync("headphones_usb_01", It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()), Times.Once,
            "应调用 SetDefaultDeviceAsync 并传入正确的设备 ID");
    }

    [Fact]
    public async Task Given_RuleWithoutAudioAction_When_ManualTrigger_Then_DoesNotCallSetDefaultDevice()
    {
        var rule = CreateRule(audioDeviceId: null); // 无音频动作
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MonitorInfo>());

        var engine = CreateEngine();
        await engine.ManualTriggerAsync(rule);

        _audioMock.Verify(a => a.SetDefaultDeviceAsync(It.IsAny<string>(), It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()), Times.Never,
            "无音频动作的规则不应调用音频切换");
    }

    // ────────── SkipIfSame 行为 ──────────

    [Fact]
    public async Task Given_AlreadyOnTargetDevice_When_ManualTrigger_Then_SkipsSetDefaultDevice()
    {
        var rule = CreateRule(audioDeviceId: "headphones_01", skipIfSame: true);
        _audioMock.Setup(a => a.GetDefaultDeviceIdAsync(It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("headphones_01"); // 已经在目标设备
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MonitorInfo>());

        var engine = CreateEngine();
        await engine.ManualTriggerAsync(rule);

        _audioMock.Verify(a => a.SetDefaultDeviceAsync(It.IsAny<string>(), It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()), Times.Never,
            "SkipIfSame=true 且已在目标设备时应跳过切换");
    }

    [Fact]
    public async Task Given_DifferentDevice_When_ManualTrigger_Then_DoesCallSetDefaultDevice()
    {
        var rule = CreateRule(audioDeviceId: "headphones_01", skipIfSame: true);
        _audioMock.Setup(a => a.GetDefaultDeviceIdAsync(It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("speakers_02"); // 在不同设备
        _audioMock.Setup(a => a.SetDefaultDeviceAsync("headphones_01", It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MonitorInfo>());

        var engine = CreateEngine();
        await engine.ManualTriggerAsync(rule);

        _audioMock.Verify(a => a.SetDefaultDeviceAsync("headphones_01", It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()), Times.Once,
            "SkipIfSame=true 但不在目标设备时应执行切换");
    }

    // ────────── 亮度调节调用验证 ──────────

    [Fact]
    public async Task Given_RuleWithBrightnessAction_When_ManualTrigger_Then_CallsSetBrightness()
    {
        var rule = CreateRule(brightnessPercent: 75, monitorIndex: -1);
        var monitors = new List<MonitorInfo>
        {
            new() { Id = "ddc_mon1", MonitorIndex = 0 },
            new() { Id = "ddc_mon2", MonitorIndex = 1 }
        };
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(monitors);
        _displayMock.Setup(d => d.SetBrightnessAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var engine = CreateEngine();
        await engine.ManualTriggerAsync(rule);

        _displayMock.Verify(d => d.SetBrightnessAsync("ddc_mon1", 75, It.IsAny<CancellationToken>()), Times.Once);
        _displayMock.Verify(d => d.SetBrightnessAsync("ddc_mon2", 75, It.IsAny<CancellationToken>()), Times.Once,
            "MonitorIndex=-1 时应设置所有显示器");
    }

    [Fact]
    public async Task Given_SpecificMonitorIndex_When_ManualTrigger_Then_OnlySetsThatMonitor()
    {
        var rule = CreateRule(brightnessPercent: 40, monitorIndex: 0);
        var monitors = new List<MonitorInfo>
        {
            new() { Id = "ddc_mon1", MonitorIndex = 0 },
            new() { Id = "ddc_mon2", MonitorIndex = 1 }
        };
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(monitors);
        _displayMock.Setup(d => d.SetBrightnessAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var engine = CreateEngine();
        await engine.ManualTriggerAsync(rule);

        _displayMock.Verify(d => d.SetBrightnessAsync("ddc_mon1", 40, It.IsAny<CancellationToken>()), Times.Once);
        _displayMock.Verify(d => d.SetBrightnessAsync("ddc_mon2", It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never,
            "仅应调节指定索引的显示器");
    }

    [Fact]
    public async Task Given_RuleWithoutBrightness_When_ManualTrigger_Then_DoesNotCallSetBrightness()
    {
        var rule = CreateRule(brightnessPercent: -1); // 无亮度动作
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MonitorInfo>());

        var engine = CreateEngine();
        await engine.ManualTriggerAsync(rule);

        _displayMock.Verify(d => d.SetBrightnessAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never,
            "无亮度动作的规则不应调用亮度调节");
    }

    // ────────── 还原默认 ──────────

    [Fact]
    public async Task Given_Engine_When_RestoreDefaults_Then_CallsBothRestoreMethods()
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

    // ────────── 异常处理：Mock 抛异常不崩溃 ──────────

    [Fact]
    public async Task Given_AudioControllerThrows_When_ManualTrigger_Then_DoesNotCrash()
    {
        var rule = CreateRule(audioDeviceId: "bad_device");
        _audioMock.Setup(a => a.GetDefaultDeviceIdAsync(It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Device not found"));
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MonitorInfo>());

        var engine = CreateEngine();

        // 不应抛出异常
        await engine.Invoking(e => e.ManualTriggerAsync(rule))
            .Should().NotThrowAsync("引擎应捕获控制器异常不崩溃");
    }

    [Fact]
    public async Task Given_DisplayControllerThrows_When_ManualTrigger_Then_DoesNotCrash()
    {
        var rule = CreateRule(brightnessPercent: 50);
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("DDC communication failed"));

        var engine = CreateEngine();

        await engine.Invoking(e => e.ManualTriggerAsync(rule))
            .Should().NotThrowAsync("亮度调节失败不应导致引擎崩溃");
    }

    // ────────── 参数值验证 ──────────

    [Fact]
    public async Task Given_MultipleRules_When_ManualTrigger_Then_EachGetsCorrectParams()
    {
        var rule1 = CreateRule(audioDeviceId: "device_A", brightnessPercent: 30);
        var rule2 = CreateRule(audioDeviceId: "device_B", brightnessPercent: 80);

        _audioMock.Setup(a => a.GetDefaultDeviceIdAsync(It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>())).ReturnsAsync("default");
        _audioMock.Setup(a => a.SetDefaultDeviceAsync(It.IsAny<string>(), It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MonitorInfo> { new() { Id = "mon1", MonitorIndex = 0 } });
        _displayMock.Setup(d => d.SetBrightnessAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var engine = CreateEngine();

        await engine.ManualTriggerAsync(rule1);
        await engine.ManualTriggerAsync(rule2);

        // 验证每个规则的音频切换用了正确参数
        _audioMock.Verify(a => a.SetDefaultDeviceAsync("device_A", It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()), Times.Once);
        _audioMock.Verify(a => a.SetDefaultDeviceAsync("device_B", It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_BrightnessPercentBoundary_When_ManualTrigger_Then_PassesCorrectValue()
    {
        var rule0 = CreateRule(brightnessPercent: 0);
        var rule50 = CreateRule(brightnessPercent: 50);
        var rule100 = CreateRule(brightnessPercent: 100);

        var monitors = new List<MonitorInfo> { new() { Id = "mon", MonitorIndex = 0 } };
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(monitors);
        _displayMock.Setup(d => d.SetBrightnessAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var engine = CreateEngine();

        await engine.ManualTriggerAsync(rule0);
        await engine.ManualTriggerAsync(rule50);
        await engine.ManualTriggerAsync(rule100);

        _displayMock.Verify(d => d.SetBrightnessAsync("mon", 0, It.IsAny<CancellationToken>()), Times.Once, "0% 应正确传递");
        _displayMock.Verify(d => d.SetBrightnessAsync("mon", 50, It.IsAny<CancellationToken>()), Times.Once, "50% 应正确传递");
        _displayMock.Verify(d => d.SetBrightnessAsync("mon", 100, It.IsAny<CancellationToken>()), Times.Once, "100% 应正确传递");
    }

    // ────────── Cooldown 延迟 ──────────

    [Fact]
    public async Task Given_RuleWithCooldown_When_ManualTrigger_Then_RespectsCooldown()
    {
        var rule = CreateRule(audioDeviceId: "target");
        rule.CooldownMs = 100;
        _audioMock.Setup(a => a.GetDefaultDeviceIdAsync(It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>())).ReturnsAsync("source");
        _audioMock.Setup(a => a.SetDefaultDeviceAsync("target", It.IsAny<AudioDeviceType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _displayMock.Setup(d => d.GetMonitorsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<MonitorInfo>());

        var engine = CreateEngine();
        var sw = System.Diagnostics.Stopwatch.StartNew();

        await engine.ManualTriggerAsync(rule);

        sw.Stop();
        sw.ElapsedMilliseconds.Should().BeGreaterThanOrEqualTo(90,
            "CooldownMs=100 时应至少延迟接近 100ms");
    }
}
