using PrankAndField.Core.Events;
using PrankAndField.Core.Tests.Support;

namespace PrankAndField.Core.Tests;

/// <summary>Mechanics taken from the original arcades (Track &amp; Field 1983, Hyper Sports 1984).</summary>
public class ArcadeFidelityTests
{
    private static ulong Checksum(EventSimulation sim)
    {
        var h = new StateHash();
        sim.AddChecksum(ref h);
        return h.Value;
    }

    // --- Skeet -----------------------------------------------------------------------------

    [Fact]
    public void SkeetSightAndClayPaceGrowWithTheStreakAndStopGrowing()
    {
        Assert.Equal(Rules.SkeetHitRadius, Rules.SkeetSightRadius(0), 9);
        Assert.Equal(1.0, Rules.SkeetClaySpeed(0), 9);
        for (int s = 1; s <= Rules.SkeetStreakSteps; s++)
        {
            Assert.True(Rules.SkeetSightRadius(s) > Rules.SkeetSightRadius(s - 1));
            Assert.True(Rules.SkeetClaySpeed(s) > Rules.SkeetClaySpeed(s - 1));
            // never harder than the basic clay: the time a clay spends inside the sight does not shrink
            Assert.True(Rules.SkeetSightRadius(s) / Rules.SkeetClaySpeed(s) >= Rules.SkeetHitRadius - 1e-9);
        }
        Assert.Equal(Rules.SkeetSightRadius(Rules.SkeetStreakSteps), Rules.SkeetSightRadius(50), 9);
        Assert.Equal(Rules.SkeetClaySpeed(Rules.SkeetStreakSteps), Rules.SkeetClaySpeed(50), 9);
        // the two sights never overlap
        Assert.True(2 * Rules.SkeetSightRadius(50) < Rules.SkeetRightSight - Rules.SkeetLeftSight);
    }

    [Fact]
    public void SkeetHitsEnlargeTheSightAndAMissResetsIt()
    {
        var sim = new SkeetSimulation(1, [new Athlete(0, false, "AAA")], new Rng(1));
        var e = new ButtonEdges();
        var none = new ButtonEdges();
        bool pulse = false;
        double biggest = 0;
        bool fasterClay = false;
        for (int i = 0; i < 60 * 60 && sim.Streak < 3; i++)
        {
            pulse = !pulse;
            e.Update(new InputFrame(Run1: sim.TargetInSight(0) && pulse, Run2: sim.TargetInSight(1) && pulse));
            sim.Tick(Game.TickSeconds, e, none);
            biggest = Math.Max(biggest, sim.SightRadius);
        }
        Assert.Equal(3, sim.Streak);
        Assert.Equal(Rules.SkeetHitRadius + 3 * Rules.SkeetSightGrowth, sim.SightRadius, 9);
        // the next clay leaves faster
        for (int i = 0; i < 60 * 5 && !fasterClay; i++)
        {
            e.Update(InputFrame.None);
            sim.Tick(Game.TickSeconds, e, none);
            fasterClay = sim.Targets.Any(t => t.Speed > 1.0);
            if (sim.Streak == 0) break;
        }
        Assert.True(fasterClay, "a clay released during a streak flies faster");
        // a wasted shot: back to the small sight
        while (sim.TargetInSight(0)) sim.Tick(Game.TickSeconds, none, none);
        e.Update(InputFrame.None);
        sim.Tick(Game.TickSeconds, e, none);
        e.Update(new InputFrame(Run1: true));
        sim.Tick(Game.TickSeconds, e, none);
        Assert.Equal(0, sim.Streak);
        Assert.Equal(Rules.SkeetHitRadius, sim.SightRadius, 9);
    }

    /// <summary>Plays a whole round shooting every clay in a sight. Returns the simulation at the result.</summary>
    private static SkeetSimulation PlaySkeet(uint seed, bool shootTheBird)
    {
        var sim = new SkeetSimulation(1, [new Athlete(0, false, "AAA")], new Rng(seed));
        var e = new ButtonEdges();
        var none = new ButtonEdges();
        bool pulse = false;
        for (int i = 0; i < 60 * 120 && sim.Phase != TurnPhase.Result && !sim.IsFinished; i++)
        {
            pulse = !pulse;
            bool fire = pulse && (shootTheBird || !sim.BonusBirdReleased);
            e.Update(new InputFrame(Run1: sim.TargetInSight(0) && fire, Run2: sim.TargetInSight(1) && fire));
            sim.Tick(Game.TickSeconds, e, none);
        }
        return sim;
    }

    [Fact]
    public void APerfectSkeetRoundReleasesABonusBirdWorthThreeThousand()
    {
        uint perfectSeed = 0;
        for (uint k = 1; k < 200 && perfectSeed == 0; k++)
        {
            uint seed = 2654435761u * k;
            if (PlaySkeet(seed, shootTheBird: false).Hits == Rules.SkeetTargets) perfectSeed = seed;
        }
        Assert.True(perfectSeed != 0, "some seed gives a perfect round");

        var missed = PlaySkeet(perfectSeed, shootTheBird: false);
        var shot = PlaySkeet(perfectSeed, shootTheBird: true);
        Assert.True(missed.BonusBirdReleased);
        Assert.True(shot.BonusBirdReleased);
        // the bird is a bonus, not a twenty-first hit
        Assert.Equal(Rules.SkeetTargets, shot.Hits);
        Assert.Equal(Rules.SkeetTargets, shot.Launched);
        Assert.Equal(Rules.SkeetTargets, shot.MarkFor(0));
        Assert.Equal(Rules.SkeetPerfectBonus, shot.BonusPoints[0] - missed.BonusPoints[0]);
        Assert.NotEqual(Checksum(shot), Checksum(missed));
    }

    [Fact]
    public void AnImperfectSkeetRoundHasNoBonusBird()
    {
        var sim = new SkeetSimulation(1, [new Athlete(0, false, "AAA")], new Rng(1));
        var none = new ButtonEdges();
        for (int i = 0; i < 60 * 90 && !sim.IsFinished; i++) sim.Tick(Game.TickSeconds, none, none);
        Assert.True(sim.IsFinished);
        Assert.False(sim.BonusBirdReleased);
    }

    // --- Archery ---------------------------------------------------------------------------

    [Fact]
    public void ArcheryElevationOfFiveHitsTheMiddleOfTheRange()
    {
        static double HeightAtTarget(double elevation)
        {
            double rad = Rules.ArcheryLaunchAngle(elevation) * Math.PI / 180.0, x = Rules.ArcheryTargetX, v = Rules.ArrowSpeed;
            return Rules.ArcheryBowHeight + x * Math.Tan(rad) - Ballistics.G * x * x / (2 * v * v * Math.Cos(rad) * Math.Cos(rad));
        }
        // 5.0 with no wind is a bullseye on a target at the middle of its travel
        Assert.Equal(10, Rules.ArcheryPoints(HeightAtTarget(Rules.ArcheryIdealAngle) - Rules.ArcheryTargetCentre));
        // the whole travel of the target is inside the dial, and a flat arrow falls short
        Assert.True(HeightAtTarget(0) < 0, "a flat arrow lands on the ground before the target");
        Assert.True(HeightAtTarget(Rules.ArcheryMaxAngle) > Rules.ArcheryTargetCentre + Rules.ArcheryTargetSwing);
        Assert.Equal(5.0, Rules.ArcheryIdealAngle);
    }

    [Fact]
    public void ArcheryShowsTheElevationWhileHeldAndTheWindFromZeroToSeven()
    {
        var sim = new ArcherySimulation(1, [new Athlete(0, false, "AAA")], new Rng(3));
        var e = new ButtonEdges();
        var none = new ButtonEdges();
        while (sim.Phase != TurnPhase.Active) sim.Tick(Game.TickSeconds, none, none);
        Assert.InRange(sim.WindLevel, -Rules.ArcheryMaxWind, Rules.ArcheryMaxWind);
        Assert.Equal(sim.WindLevel / (double)Rules.ArcheryMaxWind, sim.Wind, 9);
        Assert.False(sim.ShowAngle);
        double last = 0;
        for (int i = 0; i < 12; i++)
        {
            e.Update(new InputFrame(Action: true));
            sim.Tick(Game.TickSeconds, e, none);
            Assert.True(sim.ShowAngle);
            Assert.True(sim.Angle > last);
            Assert.Equal(Rules.ArcheryLaunchAngle(sim.Angle), sim.BowAngle, 9);
            last = sim.Angle;
        }
        Assert.InRange(last, 3.5, 4.5); // 12 ticks at 20 degrees per second
    }

    [Fact]
    public void ABullseyeIsNice()
    {
        var sim = new ArcherySimulation(1, [new Athlete(0, false, "AAA")], new Rng(1));
        var bot = new Bot(0);
        int nices = 0, tens = 0, tryNo = 1;
        bool wasNice = false;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            if (sim.CurrentTry != tryNo) { tryNo = sim.CurrentTry; nices = 0; } // the stuck arrows are those of the last round
            if (sim.Nice && !wasNice) nices++;
            if (sim.Nice) Assert.Equal(10, sim.LastPoints);
            if (sim.State == ArcheryState.Scored && sim.LastPoints is > 0 and < 10) Assert.False(sim.Nice);
            wasNice = sim.Nice;
            return (bot.NextForSimulation(s), InputFrame.None);
        });
        tens = sim.Stuck.Count(a => a.Points == 10);
        Assert.True(tens >= 1, "the bot hits at least one bullseye");
        Assert.Equal(tens, nices);
    }

    // --- Swimming / dash -------------------------------------------------------------------

    [Fact]
    public void ADeadHeatPaysThreeThousandInThePoolAndOneThousandOnTheTrack()
    {
        Assert.Equal(3000, Rules.SwimTieBonus);
        Assert.Equal(1000, Rules.TieBonus);
        Assert.Equal(Rules.SwimTieBonus, TieBonus(new SwimmingSimulation(1, [new Athlete(0, false, "AAA"), new Athlete(1, false, "BBB")], new Rng(7))));
        Assert.Equal(Rules.TieBonus, TieBonus(new DashSimulation(1, [new Athlete(0, false, "AAA"), new Athlete(1, false, "BBB")], new Rng(7))));
    }

    /// <summary>Two humans with identical inputs finish in the same hundredth: returns the bonus each one got.</summary>
    private static long TieBonus(RaceSimulation sim)
    {
        var b1 = new Bot(0);
        var b2 = new Bot(1);
        SimulationRunner.RunUntilFinished(sim, s => (b1.NextForSimulation(s), b2.NextForSimulation(s)));
        Assert.True(sim.IsFinished);
        Assert.Equal(sim.MarkFor(0), sim.MarkFor(1));
        Assert.Equal(sim.BonusPoints[0], sim.BonusPoints[1]);
        return sim.BonusPoints[0];
    }

    [Fact]
    public void BreathingWithNoPromptSlowsTheSwimmer()
    {
        static double SpeedAfter(bool wastedBreath)
        {
            var sim = new SwimmingSimulation(1, [new Athlete(0, false, "AAA")], new Rng(1));
            var bot = new Bot(0);
            var e = new ButtonEdges();
            var none = new ButtonEdges();
            while (sim.Phase != RacePhase.Running) sim.Tick(Game.TickSeconds, none, none);
            for (int i = 0; i < 60; i++)
            {
                var f = bot.NextForSimulation(sim);
                if (wastedBreath && i == 59) f = f with { Action = true };
                e.Update(f);
                sim.Tick(Game.TickSeconds, e, none);
            }
            Assert.False(sim.BreathPrompt(0));
            return sim.AthleteFor(0)!.Runner.SpeedCm;
        }
        Assert.True(SpeedAfter(true) < SpeedAfter(false) * 0.9);
    }

    [Fact]
    public void EveryAlternatedRunPressAddsOneHundredCentimetresPerSecond()
    {
        var r = new Runner();
        r.Press(1);
        Assert.Equal(100, r.SpeedCm, 9);
        r.Press(2);
        Assert.Equal(200, r.SpeedCm, 9);
        r.Press(2); // the same button again is worth much less
        Assert.True(r.SpeedCm < 250);
    }

    // --- Long jump -------------------------------------------------------------------------

    [Fact]
    public void TheLongJumpGoesFarthestAtFortyTwoDegrees()
    {
        Assert.Equal(42, Rules.LongJumpBestAngle);
        double best = 0, bestAngle = 0;
        for (int deg = 0; deg <= 90; deg++)
        {
            double d = Rules.LongJumpDistance(11, deg);
            if (d > best) { best = d; bestAngle = deg; }
        }
        Assert.Equal(42, bestAngle);
        // the scale is unchanged: the best jump of a given run-up is as long as before
        Assert.Equal(0.5 * Ballistics.Range(11, 45) + 2.0, best, 9);
        Assert.True(Rules.LongJumpDistance(11, 42) > Rules.LongJumpDistance(11, 45));
    }

    [Fact]
    public void TheLongJumpAngleIsShownWhileTheButtonIsHeld()
    {
        var sim = new LongJumpSimulation(1, [new Athlete(0, false, "AAA")], new Rng(1));
        var bot = new Bot(0);
        bool shownWhileRising = false, shownOnApproach = false;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            if (sim.State == JumpState.Rising && sim.Phase == AttemptPhase.Active) shownWhileRising |= sim.ShowAngle && sim.Angle > 0;
            if (sim.State == JumpState.Approach && sim.Phase == AttemptPhase.Active) shownOnApproach |= sim.ShowAngle;
            return (bot.NextForSimulation(s), InputFrame.None);
        });
        Assert.True(shownWhileRising);
        Assert.False(shownOnApproach);
        Assert.True(sim.DidQualify(0));
    }
}
