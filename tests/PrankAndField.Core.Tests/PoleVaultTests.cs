using PrankAndField.Core.Events;
using PrankAndField.Core.Tests.Support;

namespace PrankAndField.Core.Tests;

public class PoleVaultTests
{
    private static PoleVaultSimulation New(uint seed = 1, int round = 1) => new(round, [new Athlete(0, false, "AAA")], new Rng(seed));

    private static Bot Vaulter(double plantOffset = 0, int releaseFrames = 0, bool taps = false) =>
        new(0) { PoleVaultPlantOffset = plantOffset, PoleVaultReleaseFrames = releaseFrames, PoleVaultTaps = taps };

    /// <summary>Plays the first try only and returns the simulation right after it (the other tries are left alone).</summary>
    private static (PoleVaultSimulation Sim, double Height, Attempt First) FirstTry(Bot bot, int round = 1)
    {
        var sim = New(round: round);
        double height = 0;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var pv = (PoleVaultSimulation)s;
            if (pv.CurrentTry > 1) return (InputFrame.None, InputFrame.None);
            if (pv.State is PoleVaultState.Flight or PoleVaultState.Landed) height = pv.VaultHeight;
            return (bot.NextForSimulation(s), InputFrame.None);
        });
        return (sim, height, sim.AttemptsFor(0)[0]);
    }

    [Fact]
    public void OneRunPressStartsARunUpAtTheFixedSpeedWhateverTheTaps()
    {
        var sim = New();
        var speeds = new List<double>();
        int ticks = 0;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var pv = (PoleVaultSimulation)s;
            if (pv.CurrentTry > 1 || pv.Phase != AttemptPhase.Active) return (InputFrame.None, InputFrame.None);
            ticks++;
            if (ticks < 60)
            {
                // the action button on the mark does nothing
                Assert.Equal(PoleVaultState.Ready, pv.State);
                Assert.Equal(Rules.PoleVaultApproachStart, pv.CurrentAthlete.X);
                return (new InputFrame(Action: ticks % 2 == 0), InputFrame.None);
            }
            if (ticks == 60) return (new InputFrame(Run1: true), InputFrame.None);
            if (pv.State == PoleVaultState.Approach) speeds.Add(pv.CurrentAthlete.Runner.SpeedCm);
            // hammering the RUN buttons adds nothing
            return (ticks % 2 == 0 ? new InputFrame(Run1: true) : new InputFrame(Run2: true), InputFrame.None);
        });
        Assert.NotEmpty(speeds);
        Assert.Equal(Rules.PoleVaultRunSpeed, speeds.Max());
        Assert.True(speeds.Count(v => v == Rules.PoleVaultRunSpeed) > speeds.Count / 2);
        Assert.True(sim.AttemptsFor(0)[0].Foul, "ran past the box without planting");
        Assert.True(sim.CurrentAthlete.X <= Rules.PoleVaultCrashX + 1e-9 || sim.CurrentTry > 1);
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(1.0)]
    public void MissingTheBoxIsAFoul(double offset)
    {
        var (sim, _, first) = FirstTry(Vaulter(plantOffset: offset));
        Assert.True(first.Foul);
        Assert.Equal(Rules.QualifyingMark(EventKind.PoleVault, 1), sim.BarHeightFor(0));
    }

    [Fact]
    public void APerfectPlantAndReleaseClearSixTen()
    {
        var (_, height, first) = FirstTry(Vaulter());
        Assert.False(first.Foul);
        Assert.True(height >= 6.10 && height < 6.13, $"height {height}");
        Assert.True(Rules.PoleVaultHeight(0, 0) >= 6.10);
        // one frame off the top still clears 6.10; with the taps a perfect vault reaches about 6.20
        Assert.True(Rules.PoleVaultHeight(0, Game.TickSeconds) >= 6.10);
        var (_, tapped, _) = FirstTry(Vaulter(taps: true));
        Assert.True(tapped > height + 0.03 && tapped <= height + Rules.PoleVaultTapCap + 1e-9, $"tapped {tapped}");
    }

    [Fact]
    public void ADecentVaultClearsTheFirstRoundAndTheLastBarOfRoundFourIsReachable()
    {
        // plant 30 cm off, release four frames late: still well over 5.65
        var (_, decent, first) = FirstTry(Vaulter(plantOffset: 0.3, releaseFrames: 4));
        Assert.False(first.Foul);
        Assert.True(decent > 5.75 && decent < 6.0, $"decent {decent}");
        // 6.00 (round 4, third bar) needs a near-perfect vault: two frames off is fine, five are not
        Assert.True(Rules.PoleVaultHeight(0.13, 2 * Game.TickSeconds) >= 6.00);
        Assert.True(Rules.PoleVaultHeight(0.13, 5 * Game.TickSeconds) < 5.90);
    }

    [Theory]
    [InlineData(-5)]
    [InlineData(5)]
    public void AnEarlyOrLateReleaseLosesHeight(int frames)
    {
        var (_, perfect, _) = FirstTry(Vaulter());
        var (_, off, _) = FirstTry(Vaulter(releaseFrames: frames));
        Assert.True(off < perfect - 0.2, $"{off} vs {perfect}");
        var (_, more, _) = FirstTry(Vaulter(releaseFrames: frames * 2));
        Assert.True(more < off - 0.5, $"{more} vs {off}");
    }

    [Fact]
    public void ReleasingFarTooEarlyKnocksOrMissesTheBarAndHoldingForeverIsAFoul()
    {
        var (early, _, firstEarly) = FirstTry(Vaulter(releaseFrames: -12));
        Assert.True(firstEarly.Foul);
        var (held, _, firstHeld) = FirstTry(Vaulter(releaseFrames: 1000));
        Assert.True(firstHeld.Foul);
        Assert.Equal(5.65, held.BarHeightFor(0));
    }

    [Fact]
    public void TheBarRisesAfterAClearanceAndStaysAfterAMiss()
    {
        var sim = New();
        var good = Vaulter();
        var bad = Vaulter(plantOffset: 1.0);
        var bars = new List<double>();
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var pv = (PoleVaultSimulation)s;
            if (pv.Phase == AttemptPhase.Active && bars.Count < pv.CurrentTry) bars.Add(pv.BarHeight);
            return ((pv.CurrentTry == 2 ? bad : good).NextForSimulation(s), InputFrame.None);
        }, maxSeconds: 240);
        Assert.True(sim.IsFinished);
        Assert.Equal([5.65, 5.70, 5.70], bars);
        Assert.Equal(5.70, sim.MarkFor(0));
        Assert.Equal(5.75, sim.BarHeightFor(0));
        Assert.Equal(5.90, New(round: 4).BarHeight);
        Assert.Equal(5.80, New(round: 2).BarHeight);
    }

    [Fact]
    public void TheMoleBonusDoublesOnConsecutivePerfectVaultsAndResetsOnAMiss()
    {
        var sim = New();
        var bot = Vaulter();
        SimulationRunner.RunUntilFinished(sim, s => (bot.NextForSimulation(s), InputFrame.None), maxSeconds: 240);
        Assert.Equal(1000 + 2000 + 4000, sim.BonusPoints[0]);
        Assert.Equal(3, sim.PerfectStreakFor(0));

        var broken = New();
        var perfect = Vaulter();
        var miss = Vaulter(plantOffset: 1.0);
        SimulationRunner.RunUntilFinished(broken, s =>
            ((((PoleVaultSimulation)s).CurrentTry == 2 ? miss : perfect).NextForSimulation(s), InputFrame.None), maxSeconds: 240);
        Assert.Equal(1000 + 1000, broken.BonusPoints[0]);

        // a clean vault with the tip off the centre brings no mole
        var plain = New();
        var off = Vaulter(plantOffset: 0.3);
        SimulationRunner.RunUntilFinished(plain, s => (off.NextForSimulation(s), InputFrame.None), maxSeconds: 240);
        Assert.Equal(0, plain.BonusPoints[0]);
        Assert.Equal(5.75, plain.MarkFor(0));
    }

    [Fact]
    public void OnlyAnUntouchedAttemptTimesOut()
    {
        var idle = New();
        double t = SimulationRunner.RunUntilFinished(idle, s => (InputFrame.None, InputFrame.None), maxSeconds: 200);
        Assert.True(idle.IsFinished);
        Assert.True(t > 3 * Rules.FieldAttemptTimeout);
        Assert.All(idle.AttemptsFor(0), a => Assert.True(a.Foul));

        // once RUN is pressed the attempt ends by itself well before the timeout
        var sim = New();
        bool pressed = false;
        double active = 0;
        SimulationRunner.RunUntilFinished(sim, s =>
        {
            var pv = (PoleVaultSimulation)s;
            if (pv.CurrentTry > 1) return (InputFrame.None, InputFrame.None);
            if (pv.Phase == AttemptPhase.Active) active += Game.TickSeconds;
            if (pv.Phase == AttemptPhase.Active && !pressed) { pressed = true; return (new InputFrame(Run1: true), InputFrame.None); }
            return (InputFrame.None, InputFrame.None);
        }, maxSeconds: 200);
        Assert.True(active < 6, $"active {active}");
    }

    [Fact]
    public void TheChecksumFollowsTheState()
    {
        static ulong Hash(PoleVaultSimulation s)
        {
            var h = new StateHash();
            s.AddChecksum(ref h);
            return h.Value;
        }
        static PoleVaultSimulation RunTo(Bot bot, Func<PoleVaultSimulation, bool> stop)
        {
            var sim = New();
            var e1 = new ButtonEdges();
            var e2 = new ButtonEdges();
            int guard = 0;
            while (!stop(sim) && guard++ < 5000)
            {
                e1.Update(bot.NextForSimulation(sim));
                e2.Update(InputFrame.None);
                sim.Tick(Game.TickSeconds, e1, e2);
            }
            return sim;
        }
        // same inputs, same hash
        Assert.Equal(Hash(RunTo(Vaulter(), s => s.State == PoleVaultState.Flight)), Hash(RunTo(Vaulter(), s => s.State == PoleVaultState.Flight)));
        // a different plant or a different release changes it
        Assert.NotEqual(Hash(RunTo(Vaulter(), s => s.State == PoleVaultState.Swing)), Hash(RunTo(Vaulter(plantOffset: 0.3), s => s.State == PoleVaultState.Swing)));
        // the bar and the streak after one perfect vault
        var a = RunTo(Vaulter(), s => s.CurrentTry == 2 && s.Phase == AttemptPhase.Active);
        var b = RunTo(Vaulter(plantOffset: 0.3), s => s.CurrentTry == 2 && s.Phase == AttemptPhase.Active);
        Assert.Equal(a.BarHeight, b.BarHeight);
        Assert.NotEqual(Hash(a), Hash(b));
    }

    [Fact]
    public void TheBotFinishesTheEventInAGameAndItLeadsToTheCeremony()
    {
        Assert.True(EventKind.PoleVault.IsLastOfGame());
        Assert.True(EventKind.PoleVault.IsField());
        Assert.Equal(MarkUnit.Metres, EventKind.PoleVault.Unit());
        Assert.Equal(12, (int)EventKind.PoleVault);
        var game = new Game(seed: 5);
        game.JumpToEvent(EventKind.PoleVault);
        var bot = new Bot(0, 11);
        SimulationRunner.RunUntil(game, g => g.State == GameState.EventOutcome, g => (bot.Next(g), InputFrame.None), 200);
        Assert.Equal(GameState.EventOutcome, game.State);
        Assert.IsType<PoleVaultSimulation>(game.Simulation);
        Assert.Equal(5.75, game.Simulation!.MarkFor(0));
        Assert.True(game.Simulation.DidQualify(0));
    }

    [Fact]
    public void OlderRecordBoardsStillLoad()
    {
        var r = new WorldRecords();
        Assert.Equal(6.10, r.Best(EventKind.PoleVault).Mark);
        string full = r.ToJson();
        using var doc = System.Text.Json.JsonDocument.Parse(full);
        var rows = doc.RootElement.GetProperty("records").EnumerateArray().Select(e => e.GetRawText()).ToList();
        Assert.Equal(13, rows.Count);
        foreach (int n in new[] { 6, 12 })
        {
            var old = new WorldRecords();
            Assert.True(old.TryLoadJson("{\"v\":1,\"records\":[" + string.Join(",", rows.Take(n)) + "]}"));
            Assert.Equal(6.10, old.Best(EventKind.PoleVault).Mark);
        }
        r.Submit(EventKind.PoleVault, 6.15, "SKY");
        var r2 = new WorldRecords();
        Assert.True(r2.TryLoadJson(r.ToJson()));
        Assert.Equal("SKY", r2.Best(EventKind.PoleVault).Initials);
    }
}
