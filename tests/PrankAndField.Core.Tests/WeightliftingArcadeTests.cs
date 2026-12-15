using PrankAndField.Core.Events;
using PrankAndField.Core.Tests.Support;

namespace PrankAndField.Core.Tests;

/// <summary>The lift as the 1984 arcade plays it: pick the weight, clean, jerk and hammer until the three lights.</summary>
public class WeightliftingArcadeTests
{
    private static WeightliftingSimulation New(int round = 1) => new(round, [new Athlete(0, false, "AAA")], new Rng(1));

    private static WeightliftingSimulation Run(Bot bot, int round = 1, Func<WeightliftingSimulation, InputFrame, InputFrame>? tweak = null, Action<WeightliftingSimulation>? watch = null)
    {
        var sim = New(round);
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            watch?.Invoke(sim);
            var f = bot.NextForSimulation(s);
            return (tweak is null ? f : tweak(sim, f), InputFrame.None);
        });
        Assert.True(sim.IsFinished);
        return sim;
    }

    [Fact]
    public void TheAttemptOpensOnTheWeightSelection()
    {
        var sim = New();
        var e = new ButtonEdges();
        var none = new ButtonEdges();
        for (int i = 0; i < 150; i++)
        {
            e.Update(InputFrame.None);
            sim.Tick(Game.TickSeconds, e, none);
        }
        Assert.Equal(AttemptPhase.Active, sim.Phase);
        Assert.Equal(LiftState.Select, sim.State);
        Assert.Equal(150, sim.Weight);
    }

    [Fact]
    public void RunLoadsAHeavierBarAndJumpConfirms()
    {
        var sim = Run(new Bot(0, 11) { LiftTargetKg = 170 });
        Assert.Equal(170, sim.AttemptsFor(0)[0].Mark);
        // a good lift still adds a step for the next try, on top of what was chosen
        Assert.Equal(180, sim.MarkFor(0));
    }

    [Fact]
    public void TheBarCannotBeLoadedPastTheLimit()
    {
        var sim = New();
        var e = new ButtonEdges();
        var none = new ButtonEdges();
        for (int i = 0; i < 100 + 400; i++)
        {
            e.Update(i >= 100 && i % 2 == 0 ? new InputFrame(Run1: true) : InputFrame.None);
            sim.Tick(Game.TickSeconds, e, none);
        }
        Assert.Equal(LiftState.Select, sim.State);
        Assert.Equal(Rules.WeightMax, sim.Weight);
    }

    [Fact]
    public void TheJudgesLightsComeOnOneByOne()
    {
        var seen = new List<int>();
        var sim = Run(new Bot(0, 11), watch: s =>
        {
            if (s.CurrentTry == 1 && s.Phase == AttemptPhase.Active && (seen.Count == 0 || seen[^1] != s.Lights)) seen.Add(s.Lights);
        });
        Assert.Equal([0, 1, 2, 3], seen);
        var cues = SimulationRunner.DrainCues(sim);
        Assert.Equal(3, cues.Count(c => c == AudioCue.SfxLights));
        Assert.Equal(6, cues.Count(c => c == AudioCue.SfxTick));
    }

    [Fact]
    public void TheBarMustStayUpUntilTheThirdLight()
    {
        // tapping stops as soon as the second light is on: no third light, no lift
        var sim = Run(new Bot(0, 11), tweak: (s, f) => s.State == LiftState.Hold && s.Lights >= 2 ? InputFrame.None : f);
        Assert.All(sim.AttemptsFor(0), a => Assert.True(a.Foul));
        Assert.DoesNotContain(AudioCue.SfxLights, SimulationRunner.DrainCues(sim));
    }

    [Fact]
    public void AHeavierBarNeedsFasterHands()
    {
        Assert.NotNull(Run(new Bot(0, 9) { LiftTargetKg = 180 }).MarkFor(0));
        Assert.Null(Run(new Bot(0, 9) { LiftTargetKg = 230 }).MarkFor(0));
        Assert.NotNull(Run(new Bot(0, 13) { LiftTargetKg = 230 }).MarkFor(0));
        Assert.True(Rules.JerkDecay(250) > Rules.JerkDecay(200));
    }

    [Theory]
    [InlineData(1, 7)]
    [InlineData(2, 8)]
    [InlineData(3, 9)]
    [InlineData(4, 10)]
    public void EveryRoundsStandardIsWithinHumanTapping(int round, double taps)
    {
        var sim = Run(new Bot(0, taps), round);
        Assert.True(sim.DidQualify(0), $"round {round} at {taps} taps/s: {sim.MarkFor(0)}");
    }

    [Fact]
    public void BothRunButtonsAsTheBarLandsBringTheBonus()
    {
        var sim = Run(new Bot(0, 11) { LiftBonus = true });
        Assert.Equal(3 * Rules.BonusPoints, sim.BonusPoints[0]);
        Assert.Contains(AudioCue.SfxBonus, SimulationRunner.DrainCues(sim));
    }

    [Fact]
    public void NoBonusWithoutThePressOrForHammeringThroughTheDrop()
    {
        Assert.Equal(0, Run(new Bot(0, 11)).BonusPoints[0]);
        // still mashing both buttons all the way through the celebration does not count
        bool flip = false;
        var mashed = Run(new Bot(0, 11), tweak: (s, f) =>
        {
            if (s.Phase != AttemptPhase.Active || s.State != LiftState.Lifted) return f;
            flip = !flip;
            return flip ? new InputFrame(Run1: true, Run2: true) : InputFrame.None;
        });
        Assert.NotNull(mashed.MarkFor(0));
        Assert.Equal(0, mashed.BonusPoints[0]);
    }

    [Fact]
    public void TheBarIsBackOnTheFloorWhenTheMarkGoesUp()
    {
        double? heightAtResult = null;
        Run(new Bot(0, 11), watch: s =>
        {
            if (s.CurrentTry == 1 && s.Phase == AttemptPhase.Result && heightAtResult is null) heightAtResult = s.BarHeight;
        });
        Assert.Equal(0, heightAtResult);
    }

    [Fact]
    public void TheArcadeStandardsAreUsed()
    {
        Assert.Equal(150, Rules.QualifyingMark(EventKind.Weightlifting, 1));
        Assert.Equal(165, Rules.QualifyingMark(EventKind.Weightlifting, 2));
        Assert.Equal(180, Rules.QualifyingMark(EventKind.Weightlifting, 3));
    }
}
