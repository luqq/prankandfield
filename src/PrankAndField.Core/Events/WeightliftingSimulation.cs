namespace PrankAndField.Core.Events;

public enum LiftState
{
    Select,     // choosing the weight: RUN adds a step (no going back), JUMP/THROW confirms
    Ready,      // gripping the bar, waiting for the first RUN press
    Clean,      // alternate RUN to bring the bar to the chest before time runs out
    Jerk,       // the lifter flashes: press JUMP/THROW in time
    Hold,       // keep hammering RUN: the bar goes overhead and stays there while the judges' lights come on
    Lifted,     // three white lights; the bar is then dropped to the floor
    Dropped,
}

/// <summary>
/// Weightlifting (clean and jerk), as in the 1984 arcade. The lifter first picks the weight (each RUN press
/// loads a heavier bar, JUMP/THROW confirms). Alternating RUN cleans the bar to the chest, JUMP/THROW on the
/// flash starts the jerk and from there RUN must be hammered without a pause: the bar climbs overhead and
/// has to stay up until the three judges' lights have come on one after another. Easing off drops it.
/// A good lift adds weight to the bar for the next try. Pressing both RUN buttons together just as the
/// dropped bar hits the floor after a good lift is worth a bonus.
/// </summary>
public sealed class WeightliftingSimulation : FieldEventSimulation
{
    private readonly double[] _weight = new double[2];
    private double _onTheBar;
    private int _lastButton;
    private double _cleanTime;
    private double _jerkTimer;
    private double _holdTime;
    private double _pushTime;
    private double _liftedTimer;
    private bool _bonusSpoiled;
    private bool _bonusGiven;
    private bool _resultPosted;

    public WeightliftingSimulation(int round, IReadOnlyList<Athlete> athletes, Rng rng)
        : base(EventKind.Weightlifting, round, athletes, rng)
    {
        for (int i = 0; i < 2; i++) _weight[i] = QualifyingMark;
    }

    protected override double StartX => 0;

    public LiftState State { get; private set; }

    /// <summary>Kilograms on the bar now: the current athlete's weight, still the one just lifted while the lights show.</summary>
    public double Weight => State == LiftState.Lifted ? _onTheBar : _weight[CurrentAthlete.PlayerIndex];

    /// <summary>Kilograms the player's next lift will be (before any further selection).</summary>
    public double WeightFor(int playerIndex) => _weight[playerIndex];

    /// <summary>Power built up by the presses and the power the bar needs (the clean completes at 1.0).</summary>
    public double Power { get; private set; }
    public double PowerNeeded => Rules.CleanPowerNeeded(Weight);
    public double PowerFraction => Math.Clamp(Power / PowerNeeded, 0, 1);

    /// <summary>Drive of the jerk: 0 the bar falls, <see cref="Rules.JerkDriveTop"/> arms locked overhead.</summary>
    public double Drive { get; private set; }
    public double DriveFraction => Math.Clamp(Drive / Rules.JerkDriveTop, 0, 1);

    /// <summary>True while the bar is high enough overhead for the judges' clock to run.</summary>
    public bool Overhead => State == LiftState.Hold && Drive >= Rules.JerkDriveTop * Rules.JerkOverheadFraction;

    /// <summary>Height of the bar: 0 on the floor, 1 at the chest, 2 overhead.</summary>
    public double BarHeight => State switch
    {
        LiftState.Clean => PowerFraction,
        LiftState.Jerk => 1,
        LiftState.Hold => 1 + DriveFraction,
        LiftState.Lifted => 2 * (1 - BarFall * BarFall),
        _ => 0,
    };

    /// <summary>After a good lift: 0 while the bar is still held overhead, 1 once it lies on the floor.</summary>
    public double BarFall => State == LiftState.Lifted
        ? Math.Clamp((_liftedTimer - Rules.LiftedHoldSeconds) / Rules.BarFallSeconds, 0, 1)
        : 0;

    /// <summary>True while the PRESS! prompt shows (the lifter flashes).</summary>
    public bool JerkPrompt => State == LiftState.Jerk && _jerkTimer >= Rules.JerkDelay;

    /// <summary>Fraction of the PRESS! window still open (1 when it appears, 0 when the bar drops).</summary>
    public double JerkWindowLeft => JerkPrompt ? Math.Clamp(1 - (_jerkTimer - Rules.JerkDelay) / Rules.JerkWindow, 0, 1) : 1;

    /// <summary>Seconds left to clean the bar.</summary>
    public double CleanTimeLeft => State == LiftState.Clean ? Math.Max(0, Rules.CleanTimeLimit - _cleanTime) : Rules.CleanTimeLimit;

    /// <summary>Fraction of the judges' wait completed.</summary>
    public double HoldProgress => State == LiftState.Hold ? Math.Clamp(_holdTime / Rules.HoldSeconds, 0, 1) : State == LiftState.Lifted ? 1 : 0;

    /// <summary>White lights lit by the judges so far (3 on a good lift).</summary>
    public int Lights { get; private set; }

    public override double SpeedReadout(int playerIndex) => State switch
    {
        LiftState.Ready or LiftState.Clean => PowerFraction * 1500,
        LiftState.Hold => DriveFraction * 1500,
        LiftState.Select or LiftState.Dropped => 0,
        _ => 1500,
    };

    /// <summary>Only a lifter who has not started pulling can be timed out; once the clean starts, the lift's own clocks decide.</summary>
    protected override bool AttemptIsIdle => State is LiftState.Select or LiftState.Ready;

    protected override void BeginAttempt(Athlete a)
    {
        State = LiftState.Select;
        ShowAngle = false;
        Power = 0;
        Drive = 0;
        _lastButton = 0;
        _cleanTime = 0;
        _jerkTimer = 0;
        _holdTime = 0;
        _pushTime = 0;
        _liftedTimer = 0;
        _bonusSpoiled = false;
        _bonusGiven = false;
        _resultPosted = false;
        Lights = 0;
        a.X = 0;
        a.Runner.Locked = true;
        a.Rotation = 0;
        a.Pose = Pose.Idle;
    }

    protected override void TickAttempt(double dt, Athlete a, ButtonEdges e)
    {
        switch (State)
        {
            case LiftState.Select:
                a.Pose = Pose.Idle;
                if (e.ActionPressed)
                {
                    State = LiftState.Ready;
                    a.Pose = Pose.Land;
                    Cue(AudioCue.SfxMenuSelect);
                }
                else if (e.AnyRunPressed && _weight[a.PlayerIndex] + Rules.WeightStep <= Rules.WeightMax)
                {
                    // one step per tick however many buttons went down: there is no way back
                    _weight[a.PlayerIndex] = Rules.Snap(_weight[a.PlayerIndex] + Rules.WeightStep);
                    Cue(AudioCue.SfxClank);
                }
                break;

            case LiftState.Ready:
                a.Pose = Pose.Land;
                if (e.AnyRunPressed)
                {
                    State = LiftState.Clean;
                    Cue(AudioCue.SfxClank);
                    Power += Presses(e);
                }
                break;

            case LiftState.Clean:
                _cleanTime += dt;
                Power = Math.Max(0, Power - Rules.CleanDecay * dt);
                Power += Presses(e);
                a.Pose = PowerFraction < 0.5 ? Pose.Land : Pose.Clean;
                if (Power >= PowerNeeded)
                {
                    Power = PowerNeeded;
                    State = LiftState.Jerk;
                    _jerkTimer = 0;
                    a.Pose = Pose.Clean;
                    Cue(AudioCue.SfxClank);
                }
                else if (_cleanTime >= Rules.CleanTimeLimit)
                {
                    Drop(a);
                }
                break;

            case LiftState.Jerk:
                _jerkTimer += dt;
                a.Pose = Pose.Clean;
                if (e.ActionPressed)
                {
                    if (_jerkTimer >= Rules.JerkDelay) BeginHold(a);
                    else Drop(a); // too early
                }
                else if (_jerkTimer > Rules.JerkDelay + Rules.JerkWindow)
                {
                    Drop(a); // never pressed
                }
                break;

            case LiftState.Hold:
                _pushTime += dt;
                Drive -= Rules.JerkDecay(Weight) * dt;
                Drive = Math.Min(Rules.JerkDriveTop, Drive + Presses(e));
                a.Pose = DriveFraction < 0.45 ? Pose.Clean : Pose.Lift;
                if (Drive <= 0 || _pushTime >= Rules.JerkTimeLimit)
                {
                    Drop(a);
                    break;
                }
                if (Overhead)
                {
                    // the judges answer one at a time while the bar stays up
                    _holdTime += dt;
                    int lit = Math.Min(3, (int)Math.Floor(_holdTime / (Rules.HoldSeconds / 3) + 1e-9));
                    if (lit > Lights)
                    {
                        Lights = lit;
                        Cue(lit == 3 ? AudioCue.SfxLights : AudioCue.SfxTick);
                    }
                    if (Lights == 3) Lifted(a);
                }
                break;

            case LiftState.Lifted:
                TickLifted(dt, a, e);
                break;
        }
    }

    /// <summary>Sum of the impulses of this tick's RUN presses: alternating buttons is worth three times a repeat.</summary>
    private double Presses(ButtonEdges e)
    {
        double sum = 0;
        if (e.Run1Pressed) sum += Press(1);
        if (e.Run2Pressed) sum += Press(2);
        return sum;
    }

    private double Press(int button)
    {
        double impulse = _lastButton == 0 || _lastButton != button ? Rules.CleanImpulseAlternate : Rules.CleanImpulseRepeat;
        _lastButton = button;
        return impulse;
    }

    private void BeginHold(Athlete a)
    {
        State = LiftState.Hold;
        _holdTime = 0;
        _pushTime = 0;
        _lastButton = 0;
        Drive = Rules.JerkDriveStart;
        a.Pose = Pose.Clean;
        Cue(AudioCue.SfxClank);
    }

    private void Lifted(Athlete a)
    {
        State = LiftState.Lifted;
        _liftedTimer = 0;
        a.Rotation = 0;
        a.Pose = Pose.Lift;
        int p = a.PlayerIndex;
        _onTheBar = _weight[p];
        _weight[p] = Rules.Snap(Math.Min(Rules.WeightMax, _weight[p] + Rules.WeightStep));
    }

    /// <summary>
    /// The good lift is shown for a moment, then the bar is let go. Both RUN buttons pressed together as it
    /// hits the floor (and not hammered on the way down) bring the hidden bonus.
    /// </summary>
    private void TickLifted(double dt, Athlete a, ButtonEdges e)
    {
        _liftedTimer += dt;
        double floor = Rules.LiftedHoldSeconds + Rules.BarFallSeconds;
        bool inWindow = Math.Abs(_liftedTimer - floor) <= Rules.BarBonusWindow;
        if (!_resultPosted && _liftedTimer >= Rules.LiftedHoldSeconds)
        {
            // the lifter lets go and steps back; the attempt stays live until the bar has landed
            _resultPosted = true;
            a.Pose = Pose.Celebrate;
        }
        if (e.AnyRunPressed)
        {
            if (inWindow && !_bonusSpoiled && !_bonusGiven && e.Current.Run1 && e.Current.Run2)
            {
                _bonusGiven = true;
                AwardBonus(a.PlayerIndex, Rules.BonusPoints, "girls", 0, 0);
            }
            else if (_liftedTimer > Rules.BarBonusQuietAfter && !inWindow)
            {
                _bonusSpoiled = true; // still hammering: no bonus for mashing through the drop
            }
        }
        if (_liftedTimer >= floor && _liftedTimer - dt < floor) Cue(AudioCue.SfxClank);
        if (_liftedTimer >= floor + Rules.BarBonusWindow) CompleteAttempt(Attempt.Of(_onTheBar), 2.2);
    }

    private void Drop(Athlete a)
    {
        State = LiftState.Dropped;
        Lights = 0;
        a.Rotation = 0;
        a.Pose = Pose.Collapse;
        Cue(AudioCue.SfxClank);
        CompleteAttempt(Attempt.Fouled, 2.2);
    }

    protected override void TickAfterAttempt(double dt, Athlete a)
    {
        if (State == LiftState.Lifted) a.Pose = Pose.Celebrate;
    }

    protected override void OnAttemptCompleted(Athlete a, Attempt result) => a.Runner.Locked = false;

    public override void AddChecksum(ref StateHash h)
    {
        base.AddChecksum(ref h);
        h.Add((int)State);
        h.Add(_weight[0]);
        h.Add(_weight[1]);
        h.Add(_onTheBar);
        h.Add(Power);
        h.Add(Drive);
        h.Add(_lastButton);
        h.Add(_cleanTime);
        h.Add(_jerkTimer);
        h.Add(_holdTime);
        h.Add(_pushTime);
        h.Add(_liftedTimer);
        h.Add(_bonusSpoiled);
        h.Add(_bonusGiven);
        h.Add(_resultPosted);
        h.Add(Lights);
    }
}
