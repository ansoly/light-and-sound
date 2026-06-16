using FluentAssertions;
using PerAppTuner.Core.Models;
using PerAppTuner.Core.Services;

namespace PerAppTuner.Tests.Services;

/// <summary>
/// ActivationStack 单元测试。
/// 覆盖 latest-wins 还原策略的所有核心场景 (AC3/AC4)。
/// </summary>
public class ActivationStackTests
{
    private static Rule CreateRule(string name = "Test Rule") => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Match = new MatchCondition { Value = "test.exe" }
    };

    private static Dictionary<string, int> BrightnessSnapshot(int value = 50) => new()
    {
        ["ddc_00010001"] = value
    };

    // ────────── Push / Pop 基本操作 ──────────

    [Fact]
    public void Given_EmptyStack_When_PushSingle_Then_CountEqualsOne()
    {
        var stack = new ActivationStack();
        var rule = CreateRule();

        stack.Push(rule, "device1", BrightnessSnapshot());

        stack.Count.Should().Be(1);
    }

    [Fact]
    public void Given_EmptyStack_When_Pop_Then_ReturnsNullAndNoRestore()
    {
        var stack = new ActivationStack();

        var (entry, shouldRestore) = stack.Pop(Guid.NewGuid());

        entry.Should().BeNull();
        shouldRestore.Should().BeFalse();
    }

    // ────────── 单进单出 (AC3) ──────────

    [Fact]
    public void Given_SingleRuleActive_When_ProcessExits_Then_RestoresToPreviousState()
    {
        var stack = new ActivationStack();
        var rule = CreateRule();
        var prevAudio = "speakers_01";
        var prevBrightness = BrightnessSnapshot(80);

        stack.Push(rule, prevAudio, prevBrightness);
        var (entry, shouldRestore) = stack.Pop(rule.Id);

        entry.Should().NotBeNull();
        entry!.RuleId.Should().Be(rule.Id);
        entry.PreviousAudioDeviceId.Should().Be(prevAudio);
        entry.PreviousBrightness.Should().ContainKey("ddc_00010001").WhoseValue.Should().Be(80);
        shouldRestore.Should().BeTrue("单进单出应还原到初始状态 (AC3)");
        stack.Count.Should().Be(0);
    }

    [Fact]
    public void Given_SingleRuleActive_When_ProcessExits_Then_EntryContainsCorrectSnapshot()
    {
        var stack = new ActivationStack();
        var rule = CreateRule("MusicApp");

        stack.Push(rule, "headphones_usb", new Dictionary<string, int> { ["mon_a"] = 60, ["mon_b"] = 40 });

        var (entry, _) = stack.Pop(rule.Id);

        entry!.RuleName.Should().Be("MusicApp");
        entry.PreviousBrightness.Should().HaveCount(2);
        entry.PushedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
    }

    // ────────── latest-wins: 后进先出 (AC4) ──────────

    [Fact]
    public void Given_TwoRulesActive_When_LastProcessExits_Then_ShouldNotRestore()
    {
        var stack = new ActivationStack();
        var ruleA = CreateRule("A");
        var ruleB = CreateRule("B");

        stack.Push(ruleA, "device_a", BrightnessSnapshot(30));
        stack.Push(ruleB, "device_b", BrightnessSnapshot(70));

        var (entryB, shouldRestoreAfterB) = stack.Pop(ruleB.Id);

        entryB.Should().NotBeNull();
        entryB!.RuleId.Should().Be(ruleB.Id);
        shouldRestoreAfterB.Should().BeFalse("A 仍在激活中，应保持 B 的值 (latest-wins / AC4)");
        stack.Count.Should().Be(1);
        stack.Top!.RuleId.Should().Be(ruleA.Id);
    }

    [Fact]
    public void Given_TwoRulesActive_When_BothExitInOrder_Then_EventuallyRestores()
    {
        var stack = new ActivationStack();
        var ruleA = CreateRule("A");
        var ruleB = CreateRule("B");

        stack.Push(ruleA, "original_device", BrightnessSnapshot(50));
        stack.Push(ruleB, "device_a", BrightnessSnapshot(70));

        // B 先退出 → 不还原
        var (_, sr1) = stack.Pop(ruleB.Id);
        sr1.Should().BeFalse();

        // A 再退出 → 还原到 original
        var (entryA, sr2) = stack.Pop(ruleA.Id);
        sr2.Should().BeTrue();
        entryA!.PreviousAudioDeviceId.Should().Be("original_device");
        entryA.PreviousBrightness["ddc_00010001"].Should().Be(50);
    }

    // ────────── latest-wins: 非栈顶退出（乱序） ──────────

    [Fact]
    public void Given_TwoRulesActive_When_FirstProcessExitsEarly_Then_ShouldNotRestore()
    {
        var stack = new ActivationStack();
        var ruleA = CreateRule("A");
        var ruleB = CreateRule("B");

        stack.Push(ruleA, "dev_a", BrightnessSnapshot(20));
        stack.Push(ruleB, "dev_b", BrightnessSnapshot(90));

        // A 先退出（非栈顶）→ B 仍在激活中，不还原
        var (removed, shouldRestore) = stack.Pop(ruleA.Id);

        removed.Should().NotBeNull();
        removed!.RuleId.Should().Be(ruleA.Id);
        shouldRestore.Should().BeFalse("B 仍在激活中 (latest-wins)");
        stack.Count.Should().Be(1);
        stack.Top!.RuleId.Should().Be(ruleB.Id);
    }

    [Fact]
    public void Given_ThreeRulesActive_When_MiddleExitsFirst_Then_StackRemainingCorrect()
    {
        var stack = new ActivationStack();
        var rA = CreateRule("A");
        var rB = CreateRule("B");
        var rC = CreateRule("C");

        stack.Push(rA, "dev_a", BrightnessSnapshot(10));
        stack.Push(rB, "dev_b", BrightnessSnapshot(50));
        stack.Push(rC, "dev_c", BrightnessSnapshot(90));

        // B 在中间先退出
        var (removed, shouldRestore) = stack.Pop(rB.Id);

        removed.Should().NotBeNull();
        shouldRestore.Should().BeFalse();
        stack.Count.Should().Be(2);
        stack.GetActiveRuleIds().Should().Contain([rA.Id, rC.Id]);
        stack.GetActiveRuleIds().Should().NotContain(rB.Id);
    }

    [Fact]
    public void Given_ThreeRulesActive_When_AllExitOutOfOrder_Then_FinallyRestores()
    {
        var stack = new ActivationStack();
        var rA = CreateRule("A");
        var rB = CreateRule("B");
        var rC = CreateRule("C");

        stack.Push(rA, "original", BrightnessSnapshot(100));
        stack.Push(rB, "mid", BrightnessSnapshot(60));
        stack.Push(rC, "last", BrightnessSnapshot(30));

        // B 先退出（中间）
        var (_, sr1) = stack.Pop(rB.Id);
        sr1.Should().BeFalse();

        // C 退出（栈顶）
        var (_, sr2) = stack.Pop(rC.Id);
        sr2.Should().BeFalse();

        // A 最后退出
        var (entry, sr3) = stack.Pop(rA.Id);
        sr3.Should().BeTrue();
        entry!.PreviousAudioDeviceId.Should().Be("original");
    }

    // ────────── Clear ──────────

    [Fact]
    public void Given_StackWithEntries_When_Clear_Then_CountIsZero()
    {
        var stack = new ActivationStack();
        stack.Push(CreateRule(), "dev", BrightnessSnapshot());
        stack.Push(CreateRule(), "dev2", BrightnessSnapshot());
        stack.Count.Should().Be(2);

        stack.Clear();

        stack.Count.Should().Be(0);
        stack.Top.Should().BeNull();
        stack.GetActiveRuleIds().Should().BeEmpty();
    }

    // ────────── GetActiveRuleIds ──────────

    [Fact]
    public void Given_StackWithEntries_When_GetActiveRuleIds_Then_ReturnsAllIds()
    {
        var stack = new ActivationStack();
        var rA = CreateRule("A");
        var rB = CreateRule("B");

        stack.Push(rA, "dev", BrightnessSnapshot());
        stack.Push(rB, "dev", BrightnessSnapshot());

        var ids = stack.GetActiveRuleIds();

        ids.Should().HaveCount(2);
        ids.Should().Contain(rA.Id);
        ids.Should().Contain(rB.Id);
    }

    // ────────── Top ──────────

    [Fact]
    public void Given_StackWithEntries_When_Top_Then_ReturnsLastPushed()
    {
        var stack = new ActivationStack();
        var rA = CreateRule("A");
        var rB = CreateRule("B");

        stack.Push(rA, "dev_a", BrightnessSnapshot(10));
        stack.Top!.RuleId.Should().Be(rA.Id);

        stack.Push(rB, "dev_b", BrightnessSnapshot(90));
        stack.Top!.RuleId.Should().Be(rB.Id);
    }

    // ────────── 快照副本不互相干扰 ──────────

    [Fact]
    public void Given_BrightnessSnapshot_When_Pushed_Then_ModifyingOriginalDoesNotAffectStack()
    {
        var stack = new ActivationStack();
        var rule = CreateRule();
        var mutableBrightness = new Dictionary<string, int> { ["mon_1"] = 50 };

        stack.Push(rule, "dev", mutableBrightness);

        // 修改外部字典
        mutableBrightness["mon_1"] = 999;
        mutableBrightness["mon_2"] = 888;

        var (entry, _) = stack.Pop(rule.Id);
        entry!.PreviousBrightness.Should().HaveCount(1);
        entry.PreviousBrightness["mon_1"].Should().Be(50, "Push 时已复制，外部修改不影响栈内快照");
    }

    // ────────── 空快照 ──────────

    [Fact]
    public void Given_EmptyBrightness_When_PushAndPop_Then_StillRestores()
    {
        var stack = new ActivationStack();
        var rule = CreateRule();

        stack.Push(rule, null, new Dictionary<string, int>());
        var (entry, shouldRestore) = stack.Pop(rule.Id);

        entry.Should().NotBeNull();
        entry!.PreviousAudioDeviceId.Should().BeNull();
        entry.PreviousBrightness.Should().BeEmpty();
        shouldRestore.Should().BeTrue();
    }
}
