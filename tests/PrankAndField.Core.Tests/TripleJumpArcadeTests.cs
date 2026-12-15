using PrankAndField.Core.Events;
using PrankAndField.Core.Tests.Support;

namespace PrankAndField.Core.Tests;

/// <summary>Triple jump details taken from the 1984 arcade: rising angles and the hidden 3000-point visitor.</summary>
public class TripleJumpArcadeTests
{
    private static TripleJumpSimulation Run(Bot bot, int round = 1)
    {
        var sim = new TripleJumpSimulation(round, [new Athlete(0, false, "AAA")], new Rng(1));
        SimulationRunner.RunUntilFinished(sim, s => (bot.NextForSimulation(s), InputFrame.None));
        Assert.True(sim.IsFinished);
        return sim;
    }

    [Fact]
    public void TheArcadeStandardsAreUsed()
    {
        Assert.Equal(12.00, Rules.QualifyingMark(EventKind.TripleJump, 1));
        Assert.Equal(14.50, Rules.QualifyingMark(EventKind.TripleJump, 2));
        Assert.Equal(15.50, Rules.QualifyingMark(EventKind.TripleJump, 3));
    }

    [Fact]
    public void EachPhaseIsLongestAtItsOwnAngle()
    {
        double[] best = [35, 41, 45];
        for (int phase = 0; phase < 3; phase++)
        {
            double top = Rules.TripleJumpPhaseDistance(phase, 10, best[phase]);
            for (double a = 5; a <= 85; a += 1)
            {
                if (Math.Abs(a - best[phase]) < 0.5) continue;
                Assert.True(Rules.TripleJumpPhaseDistance(phase, 10, a) < top, $"phase {phase} angle {a}");
            }
        }
        // for the jump (best at 45) the curve is the plain ballistic range
        Assert.Equal(0.50 * Ballistics.Range(10, 30) + 1.8, Rules.TripleJumpPhaseDistance(2, 10, 30), 9);
    }

    [Fact]
    public void RisingAnglesBeatAFlatOrASteepJump()
    {
        // the bot lets go one tick (1.83 degrees) before the launch: these land on 34.8, 40.3 and 44.0
        double rising = Run(new Bot(0, 11) { TripleJumpAngles = [32, 38, 42] }).MarkFor(0)!.Value;
        double steep = Run(new Bot(0, 11) { TripleJumpAngle = 55 }).MarkFor(0)!.Value;
        double flat = Run(new Bot(0, 11) { TripleJumpAngle = 20 }).MarkFor(0)!.Value;
        double falling = Run(new Bot(0, 11) { TripleJumpAngles = [42, 38, 32] }).MarkFor(0)!.Value;
        Assert.True(rising > steep && rising > flat && rising > falling, $"rising {rising} steep {steep} flat {flat} falling {falling}");
    }

    [Fact]
    public void ThirtyFiveFortyOneAndFortyFiveCallTheVisitor()
    {
        var sim = Run(new Bot(0, 11) { TripleJumpAngles = [32, 38, 42] });
        Assert.True(sim.SecretFound);
        Assert.InRange(sim.Angles[0], 34, 36);
        Assert.InRange(sim.Angles[1], 40, 42);
        Assert.InRange(sim.Angles[2], 44, 46);
        Assert.Equal(3 * Rules.TripleJumpSecretPoints, sim.BonusPoints[0]);
        Assert.Contains(AudioCue.SfxBonus, SimulationRunner.DrainCues(sim));
    }

    [Fact]
    public void OtherAnglesOrTheWrongOrderBringNothing()
    {
        Assert.Equal(0, Run(new Bot(0, 11)).BonusPoints[0]);
        var reversed = Run(new Bot(0, 11) { TripleJumpAngles = [42, 38, 32] });
        Assert.False(reversed.SecretFound);
        Assert.Equal(0, reversed.BonusPoints[0]);
    }

    [Fact]
    public void AFoulJumpNeverCallsTheVisitor()
    {
        var sim = Run(new Bot(0, 11) { TripleJumpAngles = [32, 38, 42], TakeoffMargin = -0.4 });
        Assert.All(sim.AttemptsFor(0), t => Assert.True(t.Foul));
        Assert.Equal(0, sim.BonusPoints[0]);
    }

    [Theory]
    [InlineData(1, 8.5)]
    [InlineData(2, 9.5)]
    [InlineData(3, 10)]
    [InlineData(4, 10.5)]
    public void TheStandardsAreWithinHumanTapping(int round, double taps)
    {
        var sim = Run(new Bot(0, taps) { TripleJumpAngles = [32, 38, 42] }, round);
        Assert.True(sim.DidQualify(0), $"round {round} at {taps} taps/s: {sim.MarkFor(0)}");
    }
}
