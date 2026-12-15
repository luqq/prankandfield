using PrankAndField.Core.Events;

namespace PrankAndField.Core.Tests.Support;

/// <summary>
/// A scripted player used by the tests: it taps the run buttons at a given rhythm and plays every event
/// with a sensible technique, so whole games can be simulated deterministically.
/// </summary>
public sealed class Bot
{
    private readonly int _player;
    private readonly double _tapsPerSecond;
    private double _tapClock;
    private int _nextButton = 1;
    private double _holdUntil = -1;
    private bool _pressedRun;
    private EventSimulation? _lastSim;
    private bool _pulse;

    public Bot(int player, double tapsPerSecond = 11)
    {
        _player = player;
        _tapsPerSecond = tapsPerSecond;
    }

    /// <summary>When true the bot never runs (used to fail events on purpose).</summary>
    public bool Lazy { get; set; }

    /// <summary>Metres before the board / line at which the bot takes off or throws.</summary>
    public double TakeoffMargin { get; set; } = 0.6;

    /// <summary>High jump: where (metres before the bar) the bot plants its foot. Defaults to the white line. The run-up is automatic.</summary>
    public double HighJumpTakeoffX { get; set; } = Rules.HighJumpZoneBest;

    /// <summary>High jump: the bot lets go of the button once the meter reaches this angle.</summary>
    public double HighJumpAngle { get; set; } = 20;

    /// <summary>Whether the bot taps RUN in the air (at its usual rhythm) for extra height.</summary>
    public bool HighJumpAirTaps { get; set; }

    /// <summary>Turns the bot completes before throwing the hammer, and the angle it holds THROW up to.</summary>
    public int HammerSpins { get; set; } = 6;
    public double HammerAngle { get; set; } = 45;

    /// <summary>Pole vault: metres past the centre of the box at which the bot aims the tip (0 is a perfect plant).</summary>
    public double PoleVaultPlantOffset { get; set; }

    /// <summary>Pole vault: frames after the top (negative: before) at which the bot lets go of the pole.</summary>
    public int PoleVaultReleaseFrames { get; set; }

    /// <summary>Pole vault: when true the bot taps RUN after letting go for the extra centimetres.</summary>
    public bool PoleVaultTaps { get; set; }

    /// <summary>Javelin: the bot lets go of the button once the dial reaches this angle (above 70 it waits for the auto-throw).</summary>
    public double JavelinAngle { get; set; } = Rules.JavelinBestAngle;

    /// <summary>Taps per second in the air during a vault (each alternated tap is half a twist).</summary>
    public double TwistTaps { get; set; } = 8;

    /// <summary>Take-off angle held for every phase of the triple jump.</summary>
    public double TripleJumpAngle { get; set; } = 40;

    /// <summary>When set, the angle at which the bot lets go in the hop, the step and the jump (the launch comes one tick later).</summary>
    public double[]? TripleJumpAngles { get; set; }

    /// <summary>Weightlifting: the bot keeps loading the bar until it weighs this much, then confirms (0 = lift what is offered).</summary>
    public double LiftTargetKg { get; set; }

    /// <summary>Weightlifting: press both RUN buttons as the bar hits the floor after a good lift.</summary>
    public bool LiftBonus { get; set; }

    /// <summary>When set, the archer aims this many metres off the centre on purpose (to test misses).</summary>
    public double AimOffset { get; set; }

    /// <summary>
    /// Picks the bow angle that puts the arrow on the predicted centre of the target: the hold time, the
    /// flight time, the drop and the wind are all known, so the bot scans the angles for the best one.
    /// </summary>
    private double AimAngle(ArcherySimulation ar)
    {
        double best = 0, bestErr = double.MaxValue;
        for (double deg = 0; deg <= Rules.ArcheryMaxAngle; deg += 0.1)
        {
            // deg is the elevation on screen; the bow is tilted ArcheryLaunchAngle(deg)
            double rad = Rules.ArcheryLaunchAngle(deg) * Math.PI / 180.0;
            double flight = ar.TargetX / (Rules.ArrowSpeed * Math.Cos(rad));
            double hold = deg / Rules.ArcheryAngleRate;
            double y = Rules.ArcheryBowHeight + ar.TargetX * Math.Tan(rad) - Ballistics.G * ar.TargetX * ar.TargetX / (2 * Rules.ArrowSpeed * Rules.ArrowSpeed * Math.Cos(rad) * Math.Cos(rad))
                       + ar.Wind * Rules.ArcheryWindLift;
            double err = Math.Abs(y - (ar.TargetYAt(hold + flight) + AimOffset));
            if (err < bestErr) { bestErr = err; best = deg; }
        }
        return best;
    }

    /// <summary>Input for the whole game: presses Start on menus, plays the events.</summary>
    public InputFrame Next(Game game)
    {
        if (game.State != GameState.Event || game.Simulation is null)
        {
            _holdUntil = -1;
            _pressedRun = false;
            return game.State switch
            {
                GameState.Title => Pulse(new InputFrame(Start: _player == 0)),
                GameState.NameEntry or GameState.RecordEntry => Pulse(new InputFrame(Start: true)),
                _ => InputFrame.None,
            };
        }
        return NextForSimulation(game.Simulation);
    }

    /// <summary>Input for a standalone simulation.</summary>
    public InputFrame NextForSimulation(EventSimulation sim)
    {
        double dt = Game.TickSeconds;
        if (!ReferenceEquals(sim, _lastSim)) { _lastSim = sim; _holdUntil = -1; _pressedRun = false; }
        if (Lazy) return InputFrame.None;

        bool run = false;
        bool action = false;
        var a = sim.AthleteFor(_player);
        switch (sim)
        {
            case SwimmingSimulation sw:
                if (sw.Phase == RacePhase.Running && a is not null && !a.Finished)
                {
                    run = Tap(dt);
                    action = sw.BreathPrompt(_player); // breathe as soon as the prompt shows
                }
                break;
            case HurdlesSimulation h:
                if (h.Phase == RacePhase.Running && a is not null && !a.Finished)
                {
                    run = Tap(dt);
                    var next = h.HurdlesFor(_player).FirstOrDefault(x => x.X > a.X - 0.2);
                    if (next is not null && !h.IsAirborne(_player))
                    {
                        double gap = next.X - a.X;
                        double v = HurdlesSimulation.AirborneSpeed(a.Runner.SpeedCm) / 100.0; // the take-off costs speed
                        if (gap > 0 && gap < v * Rules.HurdleAirTime * 0.5) action = true;
                    }
                }
                break;
            case RaceSimulation r:
                if (r.Phase == RacePhase.Running && a is not null && !a.Finished) run = Tap(dt);
                break;
            case LongJumpSimulation lj when lj.CurrentAthlete.PlayerIndex == _player && lj.Phase == AttemptPhase.Active:
                if (lj.State == JumpState.Approach)
                {
                    if (a!.X >= lj.BoardX - TakeoffMargin) { action = true; _holdUntil = sim.Elapsed + 0.38; } // lets go at about 42 degrees, the best angle
                    else run = Tap(dt);
                }
                else if (lj.State == JumpState.Rising) action = sim.Elapsed < _holdUntil;
                break;
            case JavelinSimulation jv when jv.CurrentAthlete.PlayerIndex == _player && jv.Phase == AttemptPhase.Active:
                if (jv.State == ThrowState.Approach)
                {
                    if (a!.X >= jv.LineX - TakeoffMargin) action = true;
                    else run = Tap(dt);
                }
                else if (jv.State == ThrowState.WindUp) action = jv.Angle < JavelinAngle;
                break;
            case HammerSimulation hm when hm.CurrentAthlete.PlayerIndex == _player && hm.Phase == AttemptPhase.Active:
                if (hm.State == HammerState.Ready)
                {
                    if (!_pressedRun) { _pressedRun = true; run = true; }
                }
                else if (hm.State == HammerState.Spinning)
                {
                    _pressedRun = false;
                    // one press when the ball glows red straight ahead of the thrower
                    if (hm.SpinsCompleted >= HammerSpins) action = Math.Abs(HammerSimulation.WrapDeg(hm.HammerHeading)) <= 12;
                }
                else if (hm.State == HammerState.Aiming) action = hm.Angle < HammerAngle - 1;
                break;
            case HighJumpSimulation hj when hj.CurrentAthlete.PlayerIndex == _player && hj.Phase == AttemptPhase.Active:
                // one RUN press starts the automatic run-up; tapping would add nothing
                if (hj.State == HighJumpState.Ready)
                {
                    if (!_pressedRun) { _pressedRun = true; run = true; }
                }
                else if (hj.State == HighJumpState.Approach)
                {
                    _pressedRun = false;
                    if (a!.X >= HighJumpTakeoffX) action = true;
                }
                else if (hj.State == HighJumpState.Airborne)
                {
                    // hold JUMP until the meter is down to the chosen angle, tapping RUN at the bot's rhythm
                    action = hj.Angle > HighJumpAngle;
                    if (HighJumpAirTaps) run = Tap(dt);
                }
                break;
            case PoleVaultSimulation pv when pv.CurrentAthlete.PlayerIndex == _player && pv.Phase == AttemptPhase.Active:
                // one RUN press starts the automatic run-up; hold the button so the tip lands where wanted, let go at the top
                if (pv.State == PoleVaultState.Ready)
                {
                    if (!_pressedRun) { _pressedRun = true; run = true; }
                }
                else if (pv.State is PoleVaultState.Approach or PoleVaultState.Planting)
                {
                    _pressedRun = false;
                    double step = Rules.PoleVaultRunSpeed / 100.0 * Game.TickSeconds;
                    if (pv.State == PoleVaultState.Planting || pv.TipLandingX >= Rules.PoleVaultBoxX + PoleVaultPlantOffset - step / 2) action = true;
                }
                else if (pv.State == PoleVaultState.Swing)
                    action = pv.SwingTime < Rules.PoleVaultTopTime + (PoleVaultReleaseFrames - 0.5) * Game.TickSeconds;
                else if (pv.State == PoleVaultState.Flight && PoleVaultTaps && pv.Rising) { _pulse = !_pulse; run = _pulse; }
                break;
            case SkeetSimulation sk when sk.CurrentAthlete.PlayerIndex == _player && sk.Phase == TurnPhase.Active:
                {
                    // fire the gun whose sight has a clay in it, one press every other tick
                    _pulse = !_pulse;
                    bool left = sk.TargetInSight(0) && _pulse;
                    bool right = sk.TargetInSight(1) && _pulse;
                    return new InputFrame(Run1: left, Run2: right);
                }
            case VaultSimulation v when v.CurrentAthlete.PlayerIndex == _player && v.Phase == AttemptPhase.Active:
                // one RUN press starts the automatic run-up; tapping would add nothing
                if (v.State == VaultState.Ready)
                {
                    if (!_pressedRun) { _pressedRun = true; run = true; }
                }
                else if (v.State == VaultState.Approach)
                {
                    _pressedRun = false;
                    if (a!.X >= v.BoardX - Rules.VaultBoardSweetSpot - 0.05) action = true;
                }
                else if (v.State == VaultState.OnHorse) action = v.HorseTime >= Rules.VaultPushBest - 0.02;
                else if (v.State == VaultState.Flight)
                {
                    run = Tap(dt, TwistTaps);
                    action = v.StickWindowOpen;
                }
                break;
            case ArcherySimulation ar when ar.CurrentAthlete.PlayerIndex == _player && ar.Phase == TurnPhase.Active:
                if (ar.State == ArcheryState.Aim)
                {
                    if (_holdUntil < 0) _holdUntil = AimAngle(ar);
                    action = ar.Angle < _holdUntil - 0.5; // the arrow leaves one step (1/3 of a degree) after the release
                }
                else _holdUntil = -1;
                break;
            case TripleJumpSimulation tj when tj.CurrentAthlete.PlayerIndex == _player && tj.Phase == AttemptPhase.Active:
                if (tj.State == TripleJumpState.Approach)
                {
                    if (a!.X >= tj.BoardX - TakeoffMargin) action = true;
                    else run = Tap(dt);
                }
                else if (tj.State == TripleJumpState.Rising) action = tj.Angle < (TripleJumpAngles?[tj.JumpPhase] ?? TripleJumpAngle);
                else if (tj.State == TripleJumpState.Contact) action = true;
                break;
            case WeightliftingSimulation wl when wl.CurrentAthlete.PlayerIndex == _player && wl.Phase == AttemptPhase.Active:
                if (wl.State == LiftState.Select)
                {
                    if (wl.Weight >= LiftTargetKg) action = true;
                    else return Pulse(new InputFrame(Run1: true));
                }
                else if (wl.State is LiftState.Ready or LiftState.Clean or LiftState.Hold) run = Tap(dt);
                else if (wl.State == LiftState.Jerk) action = wl.JerkPrompt;
                else if (wl.State == LiftState.Lifted && LiftBonus && wl.BarFall >= 0.9) return new InputFrame(Run1: true, Run2: true);
                break;
        }

        if (!run) return new InputFrame(Action: action);
        return _nextButton == 1 ? new InputFrame(Run1: true, Action: action) : new InputFrame(Run2: true, Action: action);
    }

    private InputFrame Pulse(InputFrame f)
    {
        _pulse = !_pulse;
        return _pulse ? f : InputFrame.None;
    }

    /// <summary>Returns true on the ticks where a button should be held (one tick per tap, alternating buttons).</summary>
    private bool Tap(double dt, double? rate = null)
    {
        double r = rate ?? _tapsPerSecond;
        _tapClock += dt;
        if (_tapClock >= 1.0 / r)
        {
            _tapClock -= 1.0 / r;
            _nextButton = _nextButton == 1 ? 2 : 1;
            return true;
        }
        return false;
    }
}

public static class SimulationRunner
{
    /// <summary>Ticks a simulation until it finishes or the time budget is exhausted. Returns elapsed seconds.</summary>
    public static double RunUntilFinished(EventSimulation sim, Func<EventSimulation, (InputFrame P1, InputFrame P2)> inputs, double maxSeconds = 120)
    {
        var e1 = new ButtonEdges();
        var e2 = new ButtonEdges();
        double t = 0;
        while (!sim.IsFinished && t < maxSeconds)
        {
            var (p1, p2) = inputs(sim);
            e1.Update(p1);
            e2.Update(p2);
            sim.Tick(Game.TickSeconds, e1, e2);
            t += Game.TickSeconds;
        }
        return t;
    }

    public static double RunUntil(Game game, Func<Game, bool> stop, Func<Game, (InputFrame P1, InputFrame P2)> inputs, double maxSeconds = 600)
    {
        double t = 0;
        while (!stop(game) && t < maxSeconds)
        {
            var (p1, p2) = inputs(game);
            game.Tick(p1, p2);
            t += Game.TickSeconds;
        }
        return t;
    }

    public static List<AudioCue> DrainCues(EventSimulation sim)
    {
        var list = new List<AudioCue>();
        while (sim.TryDequeueCue(out var c)) list.Add(c);
        return list;
    }
}
