using PrankAndField.Core.Events;
using PrankAndField.Core.Tests.Support;

namespace PrankAndField.Core.Tests;

public class LongJumpTests
{
    private static LongJumpSimulation New(uint seed = 1) => new(1, [new Athlete(0, false, "AAA")], new Rng(seed));

    [Fact]
    public void ThreeTriesThenFinished()
    {
        var sim = New();
        var bot = new Bot(0, 11);
        SimulationRunner.RunUntilFinished(sim, s => (bot.NextForSimulation(s), InputFrame.None));
        Assert.True(sim.IsFinished);
        var tries = sim.AttemptsFor(0);
        Assert.All(tries, t => Assert.True(t.Done));
        Assert.True(sim.MarkFor(0) is > 5.0 and < 12.0, $"mark {sim.MarkFor(0)}");
        Assert.True(sim.DidQualify(0));
    }

    [Fact]
    public void JumpingPastTheBoardIsAFoul()
    {
        var sim = New();
        var bot = new Bot(0, 11) { TakeoffMargin = -0.4 };
        SimulationRunner.RunUntilFinished(sim, s => (bot.NextForSimulation(s), InputFrame.None));
        Assert.All(sim.AttemptsFor(0), t => Assert.True(t.Foul));
        Assert.Null(sim.MarkFor(0));
        Assert.Contains(AudioCue.VoiceFoul, SimulationRunner.DrainCues(sim));
    }

    [Fact]
    public void LandingShortOfTheSandIsAFoulNotANegativeMark()
    {
        var sim = New();
        var bot = new Bot(0, 11) { TakeoffMargin = 12 }; // takes off far too early and lands on the runway
        SimulationRunner.RunUntilFinished(sim, s => (bot.NextForSimulation(s), InputFrame.None));
        Assert.All(sim.AttemptsFor(0), t => Assert.True(t.Foul));
        var cues = SimulationRunner.DrainCues(sim);
        Assert.Contains(AudioCue.VoiceFoul, cues);
        Assert.DoesNotContain(AudioCue.VoiceMark, cues);
    }

    [Fact]
    public void RunningIntoThePitIsAFoul()
    {
        var sim = New();
        var bot = new Bot(0, 11);
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var f = bot.NextForSimulation(s);
            return (f with { Action = false }, InputFrame.None);
        });
        Assert.All(sim.AttemptsFor(0), t => Assert.True(t.Foul));
    }

    [Fact]
    public void HoldingLongerRaisesTheAngleUpToNinety()
    {
        var sim = New();
        bool jumped = false;
        double maxAngle = 0;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var lj = (LongJumpSimulation)s;
            maxAngle = Math.Max(maxAngle, lj.Angle);
            if (lj.Phase != AttemptPhase.Active) return (InputFrame.None, InputFrame.None);
            if (lj.State == JumpState.Approach)
            {
                var a = lj.CurrentAthlete;
                if (a.X >= lj.BoardX - 0.8) { jumped = true; return (new InputFrame(Action: true), InputFrame.None); }
                return ((int)(s.Elapsed * 60) % 3 == 0 ? new InputFrame(Run1: (int)(s.Elapsed * 20) % 2 == 0, Run2: (int)(s.Elapsed * 20) % 2 == 1) : InputFrame.None, InputFrame.None);
            }
            return (new InputFrame(Action: true), InputFrame.None); // hold forever
        }, maxSeconds: 60);
        Assert.True(jumped);
        Assert.Equal(90, maxAngle, 0);
    }

    [Fact]
    public void DistanceGrowsWithSpeedAndPeaksAroundFortyFiveDegrees()
    {
        Assert.True(Rules.LongJumpDistance(12, 45) > Rules.LongJumpDistance(10, 45));
        Assert.True(Rules.LongJumpDistance(11, 45) > Rules.LongJumpDistance(11, 20));
        Assert.True(Rules.LongJumpDistance(11, 45) > Rules.LongJumpDistance(11, 80));
        Assert.True(Rules.LongJumpDistance(10.3, 45) >= 6.0, "a 10.3 m/s run-up should clear the round-1 standard");
    }
}

public class JavelinTests
{
    private static JavelinSimulation New(uint seed = 1) => new(1, [new Athlete(0, false, "AAA")], new Rng(seed));

    /// <summary>
    /// The bot keeps the button held while the dial is under its <see cref="Bot.JavelinAngle"/> and lets go on the
    /// following tick, so this target makes the javelin leave at exactly <paramref name="angle"/> (a dial value).
    /// </summary>
    private static double LetGoAt(double angle) => angle - Rules.JavelinAngleRate * Game.TickSeconds - 1e-6;

    /// <summary>Runs the first try with the bot and returns the angle the javelin left the hand at.</summary>
    private static double ReleaseAngleOfFirstTry(Bot bot, JavelinSimulation sim, Func<InputFrame, JavelinSimulation, InputFrame>? tweak = null)
    {
        double? released = null;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var jv = (JavelinSimulation)s;
            if (jv.CurrentTry == 1 && jv.State is ThrowState.Flight or ThrowState.Landed) released ??= jv.ReleaseAngle;
            var f = bot.NextForSimulation(s);
            if (tweak is not null) f = tweak(f, jv);
            return (f, InputFrame.None);
        });
        Assert.NotNull(released);
        return released!.Value;
    }

    [Fact]
    public void AGoodThrowQualifies()
    {
        var sim = New();
        var bot = new Bot(0, 11);
        SimulationRunner.RunUntilFinished(sim, s => (bot.NextForSimulation(s), InputFrame.None));
        Assert.True(sim.IsFinished);
        Assert.True(sim.MarkFor(0) is > 85 and < 110, $"mark {sim.MarkFor(0)}");
        Assert.True(sim.DidQualify(0));
    }

    [Fact]
    public void AModestRunUpReleasedNearTheBestAngleClearsTheFirstStandard()
    {
        // About 7 taps a second is a comfortable keyboard rhythm: at the best angle it clears round 1 (60 m), not round 2 (70 m).
        // The bot plants right after a tap; a run-up planted between taps carries less speed (see the ladder below).
        var sim = New();
        var bot = new Bot(0, 7);
        SimulationRunner.RunUntilFinished(sim, s => (bot.NextForSimulation(s), InputFrame.None));
        Assert.True(sim.MarkFor(0) is >= 60 and < 70, $"mark {sim.MarkFor(0)}");
        Assert.True(sim.DidQualify(0));
    }

    // Bot marks with a good plant (0.6 m before the line, just after a tap). The run-up speed kept at the plant
    // depends on where it falls between two taps, so a player at the same rhythm can throw up to ~9 m less.
    [Theory]
    [InlineData(6, 0)]  // a jog: ~50 m, out in round 1
    [InlineData(7, 1)]  // ~64 m
    [InlineData(8, 2)]  // ~72 m
    [InlineData(9, 3)]  // ~81 m
    [InlineData(10, 4)] // ~89 m
    public void EveryRoundNeedsAboutOneMoreTapPerSecond(double tapsPerSecond, int roundsCleared)
    {
        var sim = New();
        var bot = new Bot(0, tapsPerSecond);
        SimulationRunner.RunUntilFinished(sim, s => (bot.NextForSimulation(s), InputFrame.None));
        double mark = sim.MarkFor(0)!.Value;
        int cleared = 0;
        for (int round = 1; round <= Rules.MaxRound; round++)
            if (Rules.Qualifies(EventKind.JavelinThrow, round, mark)) cleared = round;
        Assert.Equal(roundsCleared, cleared);
    }

    [Fact]
    public void TheRecordNeedsAFranticRunUpAtTheBestAngle()
    {
        double MarkAt(double tapsPerSecond)
        {
            var sim = New();
            var bot = new Bot(0, tapsPerSecond);
            SimulationRunner.RunUntilFinished(sim, s => (bot.NextForSimulation(s), InputFrame.None));
            return sim.MarkFor(0)!.Value;
        }
        double record = new WorldRecords().Best(EventKind.JavelinThrow).Mark; // 99.72
        Assert.True(MarkAt(11) < record, "11 taps a second is not a record"); // ~98 m
        Assert.True(MarkAt(13) > record, "13 taps a second is");            // ~109 m
    }

    [Fact]
    public void AModestRunUpNeedsTheAngleWithinAFewDegreesOfTheBest()
    {
        double MarkAt(double angle)
        {
            var sim = New();
            var bot = new Bot(0, 7) { JavelinAngle = LetGoAt(angle) };
            Assert.Equal(angle, ReleaseAngleOfFirstTry(bot, sim), 6);
            return sim.AttemptsFor(0)[0].Mark!.Value;
        }
        Assert.True(Rules.Qualifies(EventKind.JavelinThrow, 1, MarkAt(40)), "five degrees under 45 still clears 60 m"); // ~62 m
        Assert.True(Rules.Qualifies(EventKind.JavelinThrow, 1, MarkAt(50)), "five degrees over too");                  // ~62 m
        Assert.False(Rules.Qualifies(EventKind.JavelinThrow, 1, MarkAt(35)), "ten degrees under does not");            // ~56 m
        Assert.False(Rules.Qualifies(EventKind.JavelinThrow, 1, MarkAt(55)), "ten degrees over does not");             // ~56 m
    }

    [Fact]
    public void TheDialReaches45InAThirdOfASecondAndShowsIt()
    {
        // 75 degrees a second is 1.25 a frame: 45 is one of the values the dial (and the angle box) goes through.
        Assert.Equal(1.25, Rules.JavelinAngleRate * Game.TickSeconds, 9);
        Assert.Equal(1.0 / 3.0, Rules.JavelinHoldFor(Rules.JavelinBestAngle), 9);
        Assert.Equal(2.0 / 3.0, Rules.JavelinHoldFor(Rules.JavelinAngleMax), 9);
        var sim = New();
        var bot = new Bot(0, 11) { JavelinAngle = LetGoAt(Rules.JavelinBestAngle) };
        Assert.Equal(Rules.JavelinBestAngle, ReleaseAngleOfFirstTry(bot, sim), 9);
    }

    [Fact]
    public void TheThrowerStopsAsSoonAsHePressesThrow()
    {
        var sim = New();
        var bot = new Bot(0, 11);
        double? releaseX = null;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var jv = (JavelinSimulation)s;
            if (jv.CurrentTry == 1 && jv.State is ThrowState.WindUp or ThrowState.Flight or ThrowState.Landed)
            {
                releaseX ??= jv.CurrentAthlete.X;
                Assert.Equal(releaseX.Value, jv.CurrentAthlete.X, 6);
                Assert.Equal(0, jv.CurrentAthlete.Runner.SpeedCm);
                Assert.NotEqual(Pose.Run, jv.CurrentAthlete.Pose);
            }
            return (bot.NextForSimulation(s), InputFrame.None);
        });
        Assert.NotNull(releaseX);
    }

    [Fact]
    public void TheDialStartsAt20AndClimbs75DegreesPerSecond()
    {
        var sim = New();
        var bot = new Bot(0, 11) { JavelinAngle = 1000 }; // never lets go
        var samples = new List<(double Angle, bool Shown)>();
        double? released = null;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var jv = (JavelinSimulation)s;
            if (jv.CurrentTry == 1 && jv.State == ThrowState.WindUp) samples.Add((jv.Angle, jv.ShowAngle));
            if (jv.CurrentTry == 1 && jv.State == ThrowState.Flight) released ??= jv.ReleaseAngle;
            return (bot.NextForSimulation(s), InputFrame.None);
        });
        Assert.NotEmpty(samples);
        Assert.Equal(Rules.JavelinAngleStart, samples[0].Angle, 6);
        Assert.All(samples, x => Assert.True(x.Shown)); // the dial is on screen the whole wind-up
        // every tick while held adds rate * dt...
        for (int i = 1; i < samples.Count; i++)
            Assert.Equal(samples[i - 1].Angle + Rules.JavelinAngleRate * Game.TickSeconds, samples[i].Angle, 6);
        // ...and the tick that would pass the top throws instead, at exactly the top
        Assert.True(samples[^1].Angle < Rules.JavelinAngleMax);
        Assert.True(samples[^1].Angle + Rules.JavelinAngleRate * Game.TickSeconds >= Rules.JavelinAngleMax - 1e-6);
        Assert.Equal(Rules.JavelinAngleMax, released!.Value, 6);
    }

    [Fact]
    public void HoldingPastTheTopThrowsByItselfAt70Degrees()
    {
        var sim = New();
        var bot = new Bot(0, 11) { JavelinAngle = 1000 }; // never lets go
        double windUpStart = -1, windUpEnd = -1;
        double angle = ReleaseAngleOfFirstTry(bot, sim, (f, jv) =>
        {
            if (jv.CurrentTry == 1 && jv.State == ThrowState.WindUp) { if (windUpStart < 0) windUpStart = jv.Elapsed; windUpEnd = jv.Elapsed; }
            return f;
        });
        Assert.Equal(Rules.JavelinAngleMax, angle, 6);
        Assert.InRange(windUpEnd - windUpStart, Rules.JavelinHoldFor(Rules.JavelinAngleMax) - 0.05, Rules.JavelinHoldFor(Rules.JavelinAngleMax) + 0.05);
        Assert.False(sim.AttemptsFor(0)[0].Foul);
        Assert.InRange(sim.AttemptsFor(0)[0].Mark!.Value, 25, 40); // a legal throw, a third of the ~98 m this run-up gets at 45
    }

    [Fact]
    public void ReleasingOnTheTickTheDialTopsOutIsOneThrowAt70Degrees()
    {
        // The bot lets go the moment it sees the dial one step short of the top: the sim clamps the dial
        // at 70 and sees the release on that very tick. One throw, at 70, not a foul.
        var sim = New();
        var bot = new Bot(0, 11) { JavelinAngle = Rules.JavelinAngleMax - Rules.JavelinAngleRate * Game.TickSeconds - 1e-6 };
        int throwCues = 0;
        double angle = ReleaseAngleOfFirstTry(bot, sim, (f, jv) =>
        {
            while (jv.TryDequeueCue(out var c)) if (c == AudioCue.SfxThrow && jv.CurrentTry == 1) throwCues++;
            return f;
        });
        Assert.Equal(Rules.JavelinAngleMax, angle, 6);
        Assert.Equal(1, throwCues);
        Assert.False(sim.AttemptsFor(0)[0].Foul);
    }

    [Fact]
    public void ATapThrowsAtTheBottomOfTheDial()
    {
        var sim = New();
        var bot = new Bot(0, 11) { JavelinAngle = 0 }; // lets go on the first wind-up tick
        double angle = ReleaseAngleOfFirstTry(bot, sim);
        Assert.InRange(angle, Rules.JavelinAngleStart, Rules.JavelinAngleStart + Rules.JavelinAngleRate * Game.TickSeconds + 1e-9);
        Assert.False(sim.AttemptsFor(0)[0].Foul);
        Assert.InRange(sim.AttemptsFor(0)[0].Mark!.Value, 30, 45); // a legal throw, little more than a third of the ~98 m this run-up gets at 45
    }

    [Fact]
    public void TheEndsOfTheDialThrowMuchShorterThanTheBestAngleWithTheSameRunUp()
    {
        double MarkAt(double angle)
        {
            var sim = New();
            var bot = new Bot(0, 11) { JavelinAngle = angle };
            SimulationRunner.RunUntilFinished(sim, s => (bot.NextForSimulation(s), InputFrame.None));
            return sim.AttemptsFor(0)[0].Mark!.Value;
        }
        double best = MarkAt(Rules.JavelinBestAngle); // ~98 m
        double top = MarkAt(1000);                    // held until the dial throws by itself at 70: ~31 m
        double tap = MarkAt(0);                       // let go at once, 21.25 degrees: ~36 m
        Assert.True(top < 0.4 * best, $"top {top} best {best}");
        Assert.True(tap < 0.4 * best, $"tap {tap} best {best}");
        Assert.True(Math.Abs(top - tap) < 0.1 * best, $"top {top} tap {tap}"); // the dial is symmetric around the best angle
    }

    [Fact]
    public void TheBestAngleThrowsFarthestAndTheEndsOfTheDialThrowTheSame()
    {
        double v = Rules.JavelinLaunchSpeed(10);
        double best = Rules.JavelinDistance(v, Rules.JavelinBestAngle);
        for (double a = Rules.JavelinAngleStart; a <= Rules.JavelinAngleMax; a += 1)
            Assert.True(Rules.JavelinDistance(v, a) <= best + 1e-9, $"{a} degrees beats {Rules.JavelinBestAngle}");
        Assert.Equal(Rules.JavelinDistance(v, Rules.JavelinAngleStart), Rules.JavelinDistance(v, Rules.JavelinAngleMax), 6);
        // five degrees either side of the best angle still gives 96 % of the throw, ten degrees 86 %, the ends of the dial a third
        Assert.InRange(Rules.JavelinDistance(v, Rules.JavelinBestAngle - 5) / best, 0.95, 0.98);
        Assert.InRange(Rules.JavelinDistance(v, Rules.JavelinBestAngle + 5) / best, 0.95, 0.98);
        Assert.InRange(Rules.JavelinDistance(v, Rules.JavelinBestAngle - 10) / best, 0.84, 0.89);
        Assert.InRange(Rules.JavelinDistance(v, Rules.JavelinBestAngle + 10) / best, 0.84, 0.89);
        Assert.InRange(Rules.JavelinDistance(v, Rules.JavelinAngleStart) / best, 0.28, 0.35);
        Assert.InRange(Rules.JavelinDistance(v, Rules.JavelinAngleMax) / best, 0.28, 0.35);
    }

    [Fact]
    public void TheMarkIsFixedAtTheReleaseAndNothingInFlightChangesIt()
    {
        double Mark(bool mashInFlight)
        {
            var sim = New();
            var bot = new Bot(0, 11);
            double? atRelease = null;
            SimulationRunner.RunUntilFinished(sim, s =>
            {
                var jv = (JavelinSimulation)s;
                var f = bot.NextForSimulation(s);
                if (jv.CurrentTry == 1 && jv.State == ThrowState.Flight)
                {
                    atRelease ??= jv.Distance;
                    Assert.Equal(atRelease.Value, jv.Distance, 6);
                    if (mashInFlight) f = new InputFrame(Run1: jv.Elapsed % 0.1 < 0.05, Run2: jv.Elapsed % 0.1 >= 0.05, Action: true);
                }
                return (f, InputFrame.None);
            });
            Assert.NotNull(atRelease);
            Assert.Equal(Rules.Snap(atRelease!.Value), sim.AttemptsFor(0)[0].Mark!.Value, 6);
            return sim.AttemptsFor(0)[0].Mark!.Value;
        }
        Assert.Equal(Mark(false), Mark(true), 6);
    }

    [Fact]
    public void TheMarkIsMeasuredFromTheFoulLine()
    {
        var sim = New();
        var bot = new Bot(0, 11) { TakeoffMargin = 6 }; // plants 6 m before the line
        double? landedX = null, launchX = null;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var jv = (JavelinSimulation)s;
            if (jv.CurrentTry == 1 && jv.State == ThrowState.WindUp) launchX ??= jv.CurrentAthlete.X;
            if (jv.CurrentTry == 1 && jv.State == ThrowState.Landed) landedX ??= jv.JavelinX;
            return (bot.NextForSimulation(s), InputFrame.None);
        });
        Assert.NotNull(landedX);
        Assert.True(launchX < sim.LineX - 5, $"planted at {launchX}");
        Assert.Equal(Rules.Snap(landedX!.Value - sim.LineX), sim.AttemptsFor(0)[0].Mark!.Value, 6);
    }

    [Fact]
    public void CrossingTheLineIsAFoul()
    {
        var sim = New();
        var bot = new Bot(0, 11);
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var f = bot.NextForSimulation(s);
            return (f with { Action = false }, InputFrame.None);
        });
        Assert.All(sim.AttemptsFor(0), t => Assert.True(t.Foul));
    }

    [Fact]
    public void AFastRunUpHeldToTheTopHitsTheBird()
    {
        var sim = New();
        var bot = new Bot(0, 14) { JavelinAngle = 1000 }; // hold until the dial throws by itself
        SimulationRunner.RunUntilFinished(sim, s => (bot.NextForSimulation(s), InputFrame.None));
        Assert.True(sim.BonusPoints[0] >= Rules.BonusPoints, "bird bonus expected");
        Assert.Contains(AudioCue.SfxBird, SimulationRunner.DrainCues(sim));
    }

    [Fact]
    public void AThrowAtTheBestAngleMissesTheBird()
    {
        var sim = New();
        var bot = new Bot(0, 11);
        SimulationRunner.RunUntilFinished(sim, s => (bot.NextForSimulation(s), InputFrame.None));
        Assert.Equal(0, sim.BonusPoints[0]);
        Assert.DoesNotContain(AudioCue.SfxBird, SimulationRunner.DrainCues(sim));
    }
}

public class HammerTests
{
    private static HammerSimulation New(uint seed = 1) => new(1, [new Athlete(0, false, "AAA")], new Rng(seed));

    /// <summary>Starts the spin on the first active tick and presses the action button once when <paramref name="releaseWhen"/> says so.</summary>
    /// <remarks>THROW is then held until the meter reaches <paramref name="angle"/> (45 by default).</remarks>
    private static Func<EventSimulation, (InputFrame, InputFrame)> SpinThen(Func<HammerSimulation, bool> releaseWhen, double angle = 45)
    {
        bool started = false, released = false;
        return s =>
        {
            var hm = (HammerSimulation)s;
            if (hm.Phase != AttemptPhase.Active) { started = false; released = false; return (InputFrame.None, InputFrame.None); }
            if (hm.State == HammerState.Ready && !started) { started = true; return (new InputFrame(Run1: true), InputFrame.None); }
            if (hm.State == HammerState.Spinning && !released && releaseWhen(hm)) { released = true; return (new InputFrame(Action: true), InputFrame.None); }
            if (hm.State == HammerState.Aiming) return (new InputFrame(Action: hm.Angle < angle - 1), InputFrame.None);
            return (InputFrame.None, InputFrame.None);
        };
    }

    private static double Off(HammerSimulation hm) => Math.Abs(HammerSimulation.WrapDeg(hm.HammerHeading));

    [Fact]
    public void SixSpinsAndAForwardReleaseQualify()
    {
        var sim = New();
        var bot = new Bot(0);
        SimulationRunner.RunUntilFinished(sim, s => (bot.NextForSimulation(s), InputFrame.None));
        Assert.True(sim.IsFinished);
        Assert.True(sim.MarkFor(0) is >= 73 and <= 99.99, $"mark {sim.MarkFor(0)}");
        Assert.True(sim.DidQualify(0));
    }

    [Fact]
    public void TheThrowerStandsStillWhileTheHammerFlies()
    {
        var sim = New();
        var bot = new Bot(0);
        bool sawFlight = false;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var hm = (HammerSimulation)s;
            if (hm.State is HammerState.Flight or HammerState.Landed)
            {
                sawFlight = true;
                Assert.Equal(0, hm.CurrentAthlete.Rotation);
                Assert.Equal(0, hm.CurrentAthlete.X);
                Assert.NotEqual(Pose.Spin, hm.CurrentAthlete.Pose);
            }
            return (bot.NextForSimulation(s), InputFrame.None);
        });
        Assert.True(sawFlight);
    }

    [Fact]
    public void ThePressSetsTheDirectionAndHoldingRaisesTheAngleUntilTheButtonIsReleased()
    {
        var sim = New();
        var seen = new List<double>();
        double headingAtPress = double.NaN;
        var script = SpinThen(hm => hm.SpinsCompleted >= 6 && Off(hm) <= 10, angle: 45);
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var hm = (HammerSimulation)s;
            if (hm.CurrentTry == 1 && hm.State == HammerState.Aiming)
            {
                if (seen.Count == 0) headingAtPress = HammerSimulation.WrapDeg(hm.HammerHeading);
                Assert.Equal(headingAtPress, HammerSimulation.WrapDeg(hm.HammerHeading)); // he holds the ball where the press caught it
                Assert.True(hm.ShowAngle);
                seen.Add(hm.Angle);
            }
            return script(s);
        });
        Assert.True(seen.Count >= 25, $"{seen.Count} ticks of aiming"); // 45 degrees at 90 per second: half a second
        Assert.Equal(0, seen[0]);
        for (int i = 1; i < seen.Count; i++) Assert.Equal(Rules.HammerAngleRate * Game.TickSeconds, seen[i] - seen[i - 1], 6);
        Assert.InRange(sim.ReleaseAngle, 43, 47);
        Assert.Equal(headingAtPress, sim.ThrowHeading);
        Assert.True(sim.AttemptsFor(0)[0].Mark >= 73, $"mark {sim.AttemptsFor(0)[0].Mark}");
    }

    [Fact]
    public void ABareTapThrowsFlatAndShort()
    {
        var sim = New();
        SimulationRunner.RunUntilFinished(sim, SpinThen(hm => hm.SpinsCompleted >= 6 && Off(hm) <= 10, angle: 0));
        Assert.True(sim.ReleaseAngle < 5, $"angle {sim.ReleaseAngle}");
        Assert.True(sim.AttemptsFor(0)[0].Mark < 30, $"mark {sim.AttemptsFor(0)[0].Mark}");
    }

    [Fact]
    public void TheMeterStopsAtItsMaximumAndTheHammerGoesByItself()
    {
        var sim = New();
        SimulationRunner.RunUntilFinished(sim, SpinThen(hm => hm.SpinsCompleted >= 6 && Off(hm) <= 10, angle: 999));
        Assert.Equal(Rules.HammerAngleMax, sim.ReleaseAngle);
        Assert.All(sim.AttemptsFor(0), t => Assert.True(t.Mark is > 5 and < 60, $"mark {t.Mark}"));
    }

    [Fact]
    public void FortyFiveDegreesIsTheBestAngle()
    {
        Assert.Equal(1, Rules.HammerAngleFactor(Rules.HammerBestAngle), 9);
        for (int d = 5; d <= 40; d += 5)
        {
            Assert.True(Rules.HammerAngleFactor(45 - d) < Rules.HammerAngleFactor(50 - d), $"below at {d}");
            Assert.Equal(Rules.HammerAngleFactor(45 - d), Rules.HammerAngleFactor(45 + d), 9);
        }
        Assert.True(Rules.HammerAngleFactor(38) > 0.96, "a few degrees off cost little");
        Assert.True(Rules.HammerAngleFactor(10) < 0.4);
    }

    [Fact]
    public void AThrowOutsideTheSectorFliesAndLandsFoul()
    {
        var sim = New();
        bool flew = false, whistle = false;
        var script = SpinThen(hm => hm.SpinsCompleted >= 6 && Off(hm) > Rules.HammerSectorArc + 5 && hm.InFrontHalf);
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var hm = (HammerSimulation)s;
            if (hm.State == HammerState.Flight) { flew = true; Assert.True(hm.OutOfSector); }
            return script(s);
        });
        whistle = SimulationRunner.DrainCues(sim).Contains(AudioCue.SfxWhistle);
        Assert.True(flew, "the hammer does fly");
        Assert.True(whistle);
        Assert.All(sim.AttemptsFor(0), t => Assert.True(t.Foul));
        Assert.Null(sim.MarkFor(0));
    }

    [Fact]
    public void AnywhereInsideTheSectorIsAFairThrowAtFullDistance()
    {
        double Throw(Func<HammerSimulation, bool> when)
        {
            var sim = New();
            SimulationRunner.RunUntilFinished(sim, SpinThen(hm => hm.SpinsCompleted >= 6 && when(hm)));
            return sim.AttemptsFor(0)[0].Mark ?? -1;
        }
        double centre = Throw(hm => Off(hm) <= 8);
        double edge = Throw(hm => HammerSimulation.WrapDeg(hm.HammerHeading) is >= 35 and <= 49);
        Assert.True(centre >= 73 && edge >= 73, $"{centre} / {edge}");
        Assert.True(Math.Abs(centre - edge) < 6, $"only the extra fraction of a turn and the luck differ: {centre} / {edge}");
    }

    [Fact]
    public void ReleasingBackwardsIsAFoul()
    {
        var sim = New();
        bool sawBanner = false;
        var script = SpinThen(hm => hm.SpinsCompleted >= 3 && !hm.InFrontHalf);
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            if (s.Banner == BannerKind.WrongDirection) sawBanner = true;
            return script(s);
        });
        Assert.All(sim.AttemptsFor(0), t => Assert.True(t.Foul));
        Assert.True(sawBanner);
    }

    [Fact]
    public void TenSpinsMakeTheAthleteDizzy()
    {
        var sim = New();
        bool started = false;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var hm = (HammerSimulation)s;
            if (hm.Phase != AttemptPhase.Active) { started = false; return (InputFrame.None, InputFrame.None); }
            if (hm.State == HammerState.Ready && !started) { started = true; return (new InputFrame(Run2: true), InputFrame.None); }
            return (InputFrame.None, InputFrame.None);
        });
        Assert.All(sim.AttemptsFor(0), t => Assert.True(t.Foul));
        Assert.Equal(Rules.HammerMaxSpins, sim.SpinsCompleted);
        Assert.Equal(0, sim.CurrentAthlete.Rotation);
    }

    [Fact]
    public void MoreTurnsThrowFarther()
    {
        Assert.True(Rules.HammerDistance(9.5, 1) > Rules.HammerDistance(6.5, 1));
        Assert.True(Rules.HammerDistance(6.5, 0.97) * Rules.HammerAngleFactor(37) >= 73, "six turns thrown a few degrees off 45 should reach the round-1 standard even with bad luck");
        Assert.True(Rules.HammerDistance(4.5, 1.03) < 73, "four turns are not enough even with good luck");
        Assert.True(Rules.HammerDistance(7.5, 0.97) >= 85, "seven turns straight ahead reach the round-4 standard");
    }

    [Fact]
    public void TheSpinAcceleratesSmoothly()
    {
        var sim = New();
        bool started = false;
        var steps = new List<double>();
        double last = double.NaN;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var hm = (HammerSimulation)s;
            if (hm.CurrentTry == 1 && hm.Phase == AttemptPhase.Active && hm.State == HammerState.Spinning)
            {
                if (!double.IsNaN(last)) steps.Add(hm.HammerHeading - last);
                last = hm.HammerHeading;
            }
            else last = double.NaN;
            if (hm.Phase != AttemptPhase.Active) { started = false; return (InputFrame.None, InputFrame.None); }
            if (hm.State == HammerState.Ready && !started) { started = true; return (new InputFrame(Run1: true), InputFrame.None); }
            return (InputFrame.None, InputFrame.None);
        });
        Assert.True(steps.Count > 300, "the spin lasts several seconds");
        for (int i = 1; i < steps.Count; i++)
        {
            Assert.True(steps[i] >= steps[i - 1] - 1e-9, $"the spin never slows down (tick {i}: {steps[i - 1]} -> {steps[i]})");
            Assert.True(steps[i] - steps[i - 1] < 0.2, $"no jump in speed at a revolution (tick {i}: {steps[i - 1]} -> {steps[i]})");
        }
        Assert.True(steps[0] < steps[^1] / 2, "it starts slowly and ends up much faster");
        // one tick at 60 Hz, 0.6 rev/s is 3.6 degrees; the dizzy limit is reached at 2.1 rev/s
        Assert.InRange(steps[^1], 11, 13);
        Assert.InRange(Rules.HammerSpinSpeed(0), 0.25, 0.4);
        Assert.Equal(1.5, Rules.HammerSpinSpeed(6), 6);
    }

    [Fact]
    public void TheBallGlowsRedOnlyInTheReleaseArcAndTheReadoutGrows()
    {
        var sim = New();
        double lastReadout = -1;
        bool sawRed = false, sawDark = false;
        var script = SpinThen(hm => hm.SpinsCompleted >= 2 && Off(hm) <= 10);
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var hm = (HammerSimulation)s;
            if (hm.Phase == AttemptPhase.Active && hm.State == HammerState.Spinning)
            {
                Assert.Equal(Off(hm) <= Rules.HammerSectorArc, hm.InReleaseArc);
                Assert.Equal(Off(hm) <= Rules.HammerFoulArc, hm.InFrontHalf);
                if (hm.InReleaseArc) sawRed = true; else sawDark = true;
                Assert.True(hm.SpeedReadout(0) >= lastReadout, "the SPEED bar never drops while spinning");
                lastReadout = hm.SpeedReadout(0);
            }
            else lastReadout = -1;
            return script(s);
        });
        Assert.True(sawRed && sawDark);
    }

    [Fact]
    public void HeadingWrapsAroundZero()
    {
        Assert.Equal(-10, HammerSimulation.WrapDeg(350));
        Assert.Equal(10, HammerSimulation.WrapDeg(370));
        Assert.Equal(180, Math.Abs(HammerSimulation.WrapDeg(180)));
    }
}

public class HighJumpTests
{
    private static HighJumpSimulation New(uint seed = 1, int round = 1) => new(round, [new Athlete(0, false, "AAA")], new Rng(seed));

    /// <summary>
    /// Starts the automatic run-up with one RUN press, presses JUMP once the athlete passes <paramref name="takeoffX"/>
    /// and holds it until the meter is down to <paramref name="angle"/> (all the way by default), tapping RUN in
    /// the air when <paramref name="taps"/> is above zero.
    /// </summary>
    private static Bot Jumper(double takeoffX = Rules.HighJumpZoneBest, double angle = Rules.HighJumpAngleMin, double taps = 0) =>
        new(0, taps > 0 ? taps : 11) { HighJumpTakeoffX = takeoffX, HighJumpAngle = angle, HighJumpAirTaps = taps > 0 };

    /// <summary>Plays the first try and returns the simulation as it stands when that try is over.</summary>
    private static HighJumpSimulation FirstTry(Bot bot, int round = 1, Action<HighJumpSimulation>? watch = null)
    {
        var sim = New(round: round);
        var e = new ButtonEdges();
        var none = new ButtonEdges();
        for (int i = 0; i < 60 * 40 && !(sim.CurrentTry == 1 && sim.Phase == AttemptPhase.Result); i++)
        {
            e.Update(bot.NextForSimulation(sim));
            sim.Tick(Game.TickSeconds, e, none);
            watch?.Invoke(sim);
        }
        Assert.Equal(AttemptPhase.Result, sim.Phase);
        return sim;
    }

    [Fact]
    public void OneRunPressStartsARunUpAtTheFixedSpeedAndNothingMovesBeforeIt()
    {
        var sim = New();
        var speeds = new List<double>();
        double? xAtPress = null;
        int ticks = 0;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var hj = (HighJumpSimulation)s;
            if (hj.CurrentTry > 1) return (InputFrame.None, InputFrame.None);
            if (hj.Phase != AttemptPhase.Active) return (InputFrame.None, InputFrame.None);
            ticks++;
            // JUMP on the mark is ignored; after 1.5 s of hammering it, one RUN press
            if (ticks < 90)
            {
                Assert.Equal(HighJumpState.Ready, hj.State);
                Assert.Equal(Rules.HighJumpApproachStart, hj.CurrentAthlete.X);
                return (new InputFrame(Action: ticks % 2 == 0), InputFrame.None);
            }
            if (ticks == 90) { xAtPress = hj.CurrentAthlete.X; return (new InputFrame(Run2: true), InputFrame.None); }
            if (hj.State == HighJumpState.Approach) speeds.Add(hj.CurrentAthlete.Runner.SpeedCm);
            return (InputFrame.None, InputFrame.None);
        });
        Assert.Equal(Rules.HighJumpApproachStart, xAtPress);
        Assert.NotEmpty(speeds);
        Assert.Equal(Rules.HighJumpRunSpeed, speeds.Max());
        Assert.True(speeds.Count(v => v == Rules.HighJumpRunSpeed) > speeds.Count / 2, "cruises at the fixed speed for most of the run-up");
        Assert.True(sim.AttemptsFor(0)[0].Foul, "ran into the uprights without jumping");
    }

    [Fact]
    public void TappingTheRunButtonsDuringTheRunUpAddsNothingToTheFixedSpeed()
    {
        double PeakWith(Func<int, InputFrame> runInput)
        {
            var sim = New();
            double peak = 0;
            int ticks = 0;
            SimulationRunner.RunUntilFinished(sim, s =>
            {
                var hj = (HighJumpSimulation)s;
                if (hj.CurrentTry > 1 || hj.Phase != AttemptPhase.Active) return (InputFrame.None, InputFrame.None);
                ticks++;
                if (hj.State == HighJumpState.Airborne) peak = Math.Max(peak, hj.PeakHeight);
                if (hj.State == HighJumpState.Ready) return (new InputFrame(Run1: true), InputFrame.None);
                if (hj.State == HighJumpState.Approach)
                {
                    Assert.True(hj.CurrentAthlete.Runner.SpeedCm <= Rules.HighJumpRunSpeed + 1e-9);
                    bool jump = hj.CurrentAthlete.X >= Rules.HighJumpZoneBest;
                    return (runInput(ticks) with { Action = jump }, InputFrame.None);
                }
                if (hj.State == HighJumpState.Airborne) return (new InputFrame(Action: true), InputFrame.None);
                return (InputFrame.None, InputFrame.None);
            });
            Assert.True(peak > 0);
            return peak;
        }
        double quiet = PeakWith(_ => InputFrame.None);
        double frantic = PeakWith(t => t % 2 == 0 ? new InputFrame(Run1: true) : new InputFrame(Run2: true)); // 30 taps/s
        Assert.Equal(quiet, frantic, 6);
    }

    [Fact]
    public void AGoodJumpClearsTheBarAndRaisesItForTheNextTry()
    {
        var sim = New();
        var bot = Jumper();
        var bars = new List<double>();
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            if (bars.Count == 0 || bars[^1] != sim.BarHeightFor(0)) bars.Add(sim.BarHeightFor(0));
            return (bot.NextForSimulation(s), InputFrame.None);
        });
        Assert.True(sim.IsFinished);
        var tries = sim.AttemptsFor(0);
        Assert.Equal(2.30, tries[0].Mark);
        Assert.Equal(2.34, tries[1].Mark);
        Assert.Equal(2.38, tries[2].Mark);
        Assert.Equal([2.30, 2.34, 2.38, 2.42], bars);
        Assert.Equal(2.38, sim.MarkFor(0));
        Assert.True(sim.DidQualify(0));
        Assert.Equal(0, sim.MissesFor(0));
        var cues = SimulationRunner.DrainCues(sim);
        Assert.DoesNotContain(AudioCue.SfxBarFall, cues);
        Assert.Contains(AudioCue.VoiceMark, cues);
    }

    [Theory]
    [InlineData(-2.0)]
    [InlineData(-1.4)]
    [InlineData(-1.0)]
    public void AnywhereInsideTheZoneIsGoodEnoughForTheOpeningHeight(double takeoffX)
    {
        var sim = New();
        var bot = Jumper(takeoffX: takeoffX);
        SimulationRunner.RunUntilFinished(sim, s => (bot.NextForSimulation(s), InputFrame.None));
        Assert.True(sim.AttemptsFor(0)[0].Mark.HasValue, $"take-off at {takeoffX} should clear 2.30");
    }

    [Fact]
    public void TheMeterStartsAtNinetyAndCountsDownOnlyWhileJumpIsHeld()
    {
        // "CHANGE ANGLE OF JUMP BY USING JUMP BUTTON AS OFTEN AS YOU LIKE": held for the first ten ticks,
        // let go for ten, held again to the end.
        var sim = New();
        var angles = new List<double>();
        int air = 0;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var hj = (HighJumpSimulation)s;
            if (hj.CurrentTry > 1 || hj.Phase != AttemptPhase.Active) return (InputFrame.None, InputFrame.None);
            if (hj.State == HighJumpState.Ready) return (new InputFrame(Run1: true), InputFrame.None);
            if (hj.State == HighJumpState.Approach) return (new InputFrame(Action: hj.CurrentAthlete.X >= -1.4), InputFrame.None);
            if (hj.State == HighJumpState.Airborne)
            {
                Assert.True(hj.ShowAngle);
                angles.Add(hj.Angle);
                air++;
                return (new InputFrame(Action: air <= 10 || air > 20), InputFrame.None);
            }
            return (InputFrame.None, InputFrame.None);
        });
        double step = Rules.HighJumpAngleRate * Game.TickSeconds;
        Assert.Equal(Rules.HighJumpAngleStart, angles[0]);
        Assert.Equal(90 - 10 * step, angles[10], 6);
        Assert.Equal(angles[10], angles[20], 6);              // button up: the angle stays
        Assert.Equal(angles[20] - 5 * step, angles[25], 6);   // down again: it goes on from there
        Assert.True(angles.Min() >= Rules.HighJumpAngleMin);
        for (int i = 1; i < angles.Count; i++) Assert.True(angles[i] <= angles[i - 1], "the meter never goes back up");
    }

    [Fact]
    public void ABareTapGoesStraightUpAndComesDownWhereHeTookOff()
    {
        bool crossed = false;
        var sim = FirstTry(Jumper(angle: 89.9), watch: hj => crossed |= hj.CurrentAthlete.X >= 0);
        Assert.False(crossed, "never reached the bar plane");
        Assert.True(sim.AttemptsFor(0)[0].Foul);
        Assert.InRange(sim.CurrentAthlete.X - sim.TakeoffX, 0, 0.3); // the one tick of the tap is one degree
        var held = FirstTry(Jumper());
        Assert.True(sim.PeakHeight > held.PeakHeight, $"straight up is the highest: {sim.PeakHeight} vs {held.PeakHeight}");
        Assert.Equal(0, sim.ClearanceHeight);
    }

    [Fact]
    public void TheLessAngleHeSpendsTheHigherHeGoesButHeHasToBeNearTheBar()
    {
        // Close to the bar, easing the meter down to 80 clears far more than holding all the way...
        double eased = FirstTry(Jumper(takeoffX: -0.95, angle: 80)).ClearanceHeight;
        double held = FirstTry(Jumper(takeoffX: -0.95)).ClearanceHeight;
        Assert.True(eased > held + 0.1, $"{eased} vs {held}");
        // ...but from the far end of the zone the same 80 degrees never gets him there.
        var far = FirstTry(Jumper(takeoffX: -2.0, angle: 80));
        Assert.True(far.AttemptsFor(0)[0].Foul);
        Assert.True(FirstTry(Jumper(takeoffX: -2.0)).AttemptsFor(0)[0].Mark.HasValue, "holding all the way does");
    }

    [Fact]
    public void RunPressesInTheAirAddSpeedAndHeightUpToACap()
    {
        double top = 0;
        var quiet = FirstTry(Jumper());
        var tapped = FirstTry(Jumper(taps: 8), watch: hj => top = Math.Max(top, hj.CurrentAthlete.Runner.SpeedCm));
        Assert.Equal(Rules.HighJumpRunSpeed, quiet.CurrentAthlete.Runner.SpeedCm);
        Assert.True(top > Rules.HighJumpRunSpeed + 3 * Rules.HighJumpAirBoost, $"speed {top}");
        Assert.True(tapped.ClearanceHeight > quiet.ClearanceHeight + 0.06, $"{tapped.ClearanceHeight} vs {quiet.ClearanceHeight}");
        double frantic = 0;
        FirstTry(Jumper(taps: 30), watch: hj => frantic = Math.Max(frantic, hj.CurrentAthlete.Runner.SpeedCm));
        Assert.Equal(Rules.HighJumpMaxSpeed, frantic);
    }

    [Fact]
    public void WithoutTappingTheLastBarOfTheLastRoundIsOutOfReachFromTheLine()
    {
        // Holding JUMP all the way from the white line is enough for the first rounds; round 4 ends at 2.48,
        // which wants RUN presses in the air (or a braver take-off nearer the bar).
        double plain = FirstTry(Jumper()).ClearanceHeight;
        Assert.InRange(plain, 2.40, 2.47);
        Assert.True(FirstTry(Jumper(taps: 6)).ClearanceHeight >= 2.48);
    }

    [Fact]
    public void TheBodyTurnsOverSmoothlyDuringTheFlight()
    {
        var rotations = new List<double>();
        var progress = new List<double>();
        FirstTry(Jumper(), watch: hj =>
        {
            if (hj.State != HighJumpState.Airborne) return;
            rotations.Add(hj.CurrentAthlete.Rotation);
            progress.Add(hj.FlightProgress);
        });
        Assert.True(rotations.Count > 40, $"{rotations.Count} ticks in the air");
        for (int i = 1; i < rotations.Count; i++)
        {
            Assert.True(rotations[i] >= rotations[i - 1], "never turns back");
            Assert.True(rotations[i] - rotations[i - 1] < 12, $"no jump in the rotation at tick {i}: {rotations[i - 1]} -> {rotations[i]}");
            Assert.True(progress[i] >= progress[i - 1]);
        }
        Assert.True(rotations.Max() > 100, "ends shoulders first");
    }

    [Fact]
    public void TakingOffWellBeforeTheZoneBringsTheBarDown()
    {
        var sim = New();
        var bot = Jumper(takeoffX: -2.5);
        SimulationRunner.RunUntilFinished(sim, s => (bot.NextForSimulation(s), InputFrame.None));
        Assert.All(sim.AttemptsFor(0), t => Assert.True(t.Foul));
        Assert.Equal(2.30, sim.BarHeightFor(0)); // a miss never raises the bar
        Assert.Equal(3, sim.MissesFor(0));
        Assert.Contains(AudioCue.SfxBarFall, SimulationRunner.DrainCues(sim));
    }

    [Fact]
    public void TakingOffFarTooEarlyLandsShortOfTheBar()
    {
        var sim = New();
        var bot = Jumper(takeoffX: -9.0);
        bool crossed = false;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            crossed |= sim.CurrentAthlete.X >= 0;
            return (bot.NextForSimulation(s), InputFrame.None);
        });
        Assert.False(crossed, "never reached the bar plane");
        Assert.All(sim.AttemptsFor(0), t => Assert.True(t.Foul));
        Assert.DoesNotContain(AudioCue.SfxBarFall, SimulationRunner.DrainCues(sim));
    }

    [Fact]
    public void TakingOffJustPastTheZoneStillJumpsButMeetsTheBarOnTheWayUp()
    {
        var sim = New();
        var bot = Jumper(takeoffX: -0.25);
        bool flew = false;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            flew |= ((HighJumpSimulation)s).State == HighJumpState.Airborne;
            return (bot.NextForSimulation(s), InputFrame.None);
        });
        Assert.True(flew, "a late press is still a jump, not a crash");
        Assert.All(sim.AttemptsFor(0), t => Assert.True(t.Foul));
        Assert.Contains(AudioCue.SfxBarFall, SimulationRunner.DrainCues(sim));
    }

    [Fact]
    public void RunningThroughWithoutJumpingKnocksTheBarOff()
    {
        var sim = New();
        var runner = Jumper(takeoffX: 10); // never reaches its take-off spot: just keeps running
        SimulationRunner.RunUntilFinished(sim, s => (runner.NextForSimulation(s), InputFrame.None));
        Assert.True(sim.IsFinished);
        Assert.All(sim.AttemptsFor(0), t => Assert.True(t.Foul));
        Assert.True(sim.CurrentAthlete.X <= Rules.HighJumpCrashX + 1e-9);
        Assert.Equal(HighJumpState.Missed, sim.State);
        Assert.Contains(AudioCue.SfxBarFall, SimulationRunner.DrainCues(sim));
    }

    [Fact]
    public void ARunUpStartedJustBeforeTheIdleTimeoutStillCounts()
    {
        // The 20 s idle timeout is for an untouched attempt: once the RUN button has been pressed the
        // run-up, the take-off and the flight (about 2.5 s) finish even if they cross the 20 s mark.
        var sim = New();
        var bot = Jumper();
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var hj = (HighJumpSimulation)s;
            bool waiting = hj.CurrentTry == 1 && hj.Elapsed < 1.6 + Rules.FieldAttemptTimeout - 1.5; // 1.6 s try card, then 18.5 s on the mark
            return (waiting ? InputFrame.None : bot.NextForSimulation(s), InputFrame.None);
        }, maxSeconds: 150);
        Assert.Equal(2.30, sim.AttemptsFor(0)[0].Mark);
        Assert.Equal(0, sim.MissesFor(0));
    }

    [Fact]
    public void TheBarHeightsAreInTheLockstepChecksum()
    {
        // Same inputs, same athlete motion, different opening bars: before the first attempt is over nothing
        // but the private bar heights differs, and the checksum must still tell the two games apart.
        var a = New(round: 1);
        var b = New(round: 2);
        var botA = Jumper();
        var botB = Jumper();
        var ea = new ButtonEdges();
        var eb = new ButtonEdges();
        var none = new ButtonEdges();
        int guard = 0;
        while (a.State != HighJumpState.Airborne && guard++ < 2000)
        {
            ea.Update(botA.NextForSimulation(a));
            eb.Update(botB.NextForSimulation(b));
            a.Tick(Game.TickSeconds, ea, none);
            b.Tick(Game.TickSeconds, eb, none);
        }
        Assert.Equal(HighJumpState.Airborne, a.State);
        Assert.Equal(HighJumpState.Airborne, b.State);
        Assert.Equal(a.CurrentAthlete.X, b.CurrentAthlete.X);
        var ha = new StateHash();
        var hb = new StateHash();
        a.AddChecksum(ref ha);
        b.AddChecksum(ref hb);
        Assert.NotEqual(ha.Value, hb.Value);
    }

    [Fact]
    public void TheBotClearsEveryBarOfTheLastRoundOnTheRealTickGrid()
    {
        // Take-off spots are quantised by the 60 Hz tick (about 17 cm at the fixed speed), so the round-4
        // ladder must be clearable in the simulation at an ordinary tapping rhythm.
        var sim = New(round: 4);
        var bot = Jumper(taps: 7);
        SimulationRunner.RunUntilFinished(sim, s => (bot.NextForSimulation(s), InputFrame.None));
        var tries = sim.AttemptsFor(0);
        Assert.Equal(2.40, tries[0].Mark);
        Assert.Equal(2.44, tries[1].Mark);
        Assert.Equal(2.48, tries[2].Mark);
    }

    [Fact]
    public void TheMoleAppearsWhenYouClearOnlyTheThirdTry()
    {
        var sim = New();
        var early = Jumper(takeoffX: -2.6); // knocks the bar
        var good = Jumper();
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var hj = (HighJumpSimulation)s;
            var bot = hj.CurrentTry < 3 ? early : good;
            return (bot.NextForSimulation(s), InputFrame.None);
        });
        var tries = sim.AttemptsFor(0);
        Assert.True(tries[0].Foul && tries[1].Foul);
        Assert.Equal(2.30, tries[2].Mark);
        Assert.Equal(Rules.BonusPoints, sim.BonusPoints[0]);
        Assert.Contains(AudioCue.SfxMole, SimulationRunner.DrainCues(sim));
    }

    [Fact]
    public void AnIdleAttemptTimesOutAndCountsAsAMiss()
    {
        var sim = New();
        var good = Jumper();
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var hj = (HighJumpSimulation)s;
            return (hj.CurrentTry < 3 ? InputFrame.None : good.NextForSimulation(s), InputFrame.None);
        }, maxSeconds: 120);
        Assert.True(sim.IsFinished);
        Assert.Equal(2, sim.MissesFor(0));
        Assert.Equal(2.30, sim.AttemptsFor(0)[2].Mark);
        Assert.Equal(Rules.BonusPoints, sim.BonusPoints[0]);
    }

    [Fact]
    public void EachPlayerHasHisOwnBar()
    {
        var sim = new HighJumpSimulation(1, [new Athlete(0, false, "AAA"), new Athlete(1, false, "BBB")], new Rng(3));
        var p1 = Jumper();
        var p2 = new Bot(1) { HighJumpTakeoffX = -2.6 }; // player 2 keeps missing
        double? p2BarDuringP1Second = null;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var hj = (HighJumpSimulation)s;
            if (hj.CurrentAthlete.PlayerIndex == 0 && hj.CurrentTry == 2) p2BarDuringP1Second = hj.BarHeightFor(1);
            return (p1.NextForSimulation(s), p2.NextForSimulation(s));
        }, maxSeconds: 240);
        Assert.True(sim.IsFinished);
        Assert.Equal(2.38, sim.MarkFor(0));
        Assert.Null(sim.MarkFor(1));
        Assert.Equal(2.30, p2BarDuringP1Second);
        Assert.Equal(2.42, sim.BarHeightFor(0));
        Assert.Equal(2.30, sim.BarHeightFor(1));
    }

    [Fact]
    public void TheBarStartsAtTheQualifyingHeightOfTheRound()
    {
        Assert.Equal(2.30, New(round: 1).BarHeight);
        Assert.Equal(2.34, New(round: 2).BarHeight);
        Assert.Equal(2.40, New(round: 4).BarHeight);
    }
}
