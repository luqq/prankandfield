using PrankAndField.Core.Events;
using PrankAndField.Core.Tests.Support;

namespace PrankAndField.Core.Tests;

/// <summary>Owner feedback of 15/12/2026: an easier long horse (bigger board, slower run, higher flight) and three rounds of archery.</summary>
public class VaultAndArcheryEaseTests
{
    [Fact]
    public void TheBoardZoneStaysUnderTheFeetForAThirdOfASecond()
    {
        double seconds = Rules.VaultBoardZone / (Rules.VaultRunSpeed / 100.0);
        Assert.True(seconds >= 0.3, $"board zone passes in {seconds:0.00} s");
    }

    [Fact]
    public void EvenAWeakPushLeavesTimeForTwoTwists()
    {
        // four alternated presses (two twists) at a relaxed 4 presses per second fit in the shortest flight
        Assert.True(Rules.VaultMinFlight >= 4 / 4.0 + Rules.VaultStickWindow);
        Assert.True(Rules.VaultMinHeight >= 2.0);
    }

    [Fact]
    public void ArcheryIsPlayedInThreeRoundsAndTheBestOneCounts()
    {
        var sim = new ArcherySimulation(1, [new Athlete(0, false, "AAA")], new Rng(3));
        var good = new Bot(0);
        var totals = new List<double>();
        TurnPhase last = sim.Phase;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            if (sim.Phase == TurnPhase.Result && last != TurnPhase.Result) totals.Add(sim.LastTurnScore);
            last = sim.Phase;
            // the second round is shot badly on purpose: straight away, without aiming
            return (sim.CurrentTry == 2 ? new InputFrame(Action: s.Elapsed % 1.0 < 0.05) : good.NextForSimulation(s), InputFrame.None);
        }, 300);
        Assert.True(sim.IsFinished);
        Assert.Equal(Rules.ArcheryTries, totals.Count);
        Assert.Equal(totals.Max(), sim.MarkFor(0));
        Assert.True(totals[1] < totals.Max());
    }

    [Fact]
    public void AnArcherWhoNeverShootsOnlySitsThroughOneRound()
    {
        var sim = new ArcherySimulation(1, [new Athlete(0, false, "AAA")], new Rng(3));
        double t = SimulationRunner.RunUntilFinished(sim, _ => (InputFrame.None, InputFrame.None), 300);
        Assert.True(sim.IsFinished);
        Assert.True(t < Rules.ArcheryArrows * (Rules.ArcheryTimeout + 3));
        Assert.False(sim.DidQualify(0)); // an arrow that leaves by itself may still clip the edge of the target
    }
}
