namespace PrankAndField.Core.Events;

public enum PoleVaultState
{
    Ready,      // on the mark with the pole: one press of a RUN button starts the run-up
    Approach,   // automatic run-up at a fixed speed, pole tip in the air
    Planting,   // button held: the tip comes down while he keeps running
    Swing,      // pole in the box, bending and standing up with the vaulter hanging from it
    Flight,     // let go: over (or into) the bar; RUN taps add a little height while still rising
    Landed,     // on the mat with the bar still up
    Missed,     // bar down, box missed, ran past it or held on for too long
}

/// <summary>
/// Pole vault, the seventh event of Hyper Sports (1984). One press of a RUN button and the vaulter runs up
/// by himself at a fixed speed. Near the box the player presses and HOLDS the action button: the tip of the
/// pole comes down while it is held, and where it meets the ground decides the power (the centre of the box
/// is best, outside the box is a foul). He keeps holding while the pole bends and stands up, and lets go at
/// the top (90 degrees): too early or too late loses height, far too late he comes back down with the pole.
/// Tapping RUN while still rising adds a few centimetres. Three tries per player; the bar rises
/// <see cref="Rules.PoleVaultBarStep"/> after every clearance and stays after a miss.
/// </summary>
public sealed class PoleVaultSimulation : FieldEventSimulation
{
    private readonly double[] _bar = new double[2];
    private readonly int[] _misses = new int[2];
    private readonly int[] _perfectStreak = new int[2];
    private double _plantProgress;   // 0 tip up .. 1 tip on the ground
    private double _tipX;            // where the tip met the ground
    private double _plantError;      // metres from the centre of the box
    private double _swingTime;       // seconds since the plant
    private double _releaseError;    // seconds from the top when he let go
    private double _height;          // bar this vault clears (taps included)
    private double _tapBoost;
    private double _releaseX, _releaseY;
    private double _flightTime;
    private double _fallDuration;
    private bool _checkedBar;
    private bool _dropping;          // fouled in the air: falling back to the runway

    public PoleVaultSimulation(int round, IReadOnlyList<Athlete> athletes, Rng rng)
        : base(EventKind.PoleVault, round, athletes, rng)
    {
        for (int i = 0; i < 2; i++) _bar[i] = QualifyingMark;
    }

    protected override double StartX => Rules.PoleVaultApproachStart;

    public PoleVaultState State { get; private set; }

    /// <summary>Height of the bar for the athlete vaulting now (each player has his own bar).</summary>
    public double BarHeight => _bar[CurrentAthlete.PlayerIndex];
    public double BarHeightFor(int playerIndex) => _bar[playerIndex];

    /// <summary>Misses so far in this event, per player.</summary>
    public int MissesFor(int playerIndex) => _misses[playerIndex];

    /// <summary>Consecutive perfect vaults of the player (each one doubles the mole's bonus).</summary>
    public int PerfectStreakFor(int playerIndex) => _perfectStreak[playerIndex];

    public bool BarFallen { get; private set; }

    /// <summary>0 while the bar is up, growing to 1 as it tumbles onto the mat.</summary>
    public double BarFallAnim { get; private set; }

    /// <summary>0 with the tip up in the air, 1 once it is on the ground.</summary>
    public double PlantProgress => _plantProgress;

    /// <summary>True from the moment the tip is in the box until the attempt ends.</summary>
    public bool PolePlanted => State is PoleVaultState.Swing or PoleVaultState.Flight or PoleVaultState.Landed
        || (State == PoleVaultState.Missed && _swingTime > 0);

    /// <summary>
    /// Where the tip is, or where it would meet the ground if the button were pressed now and held: the
    /// vaulter keeps running while it comes down.
    /// </summary>
    public double TipLandingX => State is PoleVaultState.Ready or PoleVaultState.Approach or PoleVaultState.Planting
        ? CurrentAthlete.X + Rules.PoleVaultRunSpeed / 100.0 * Rules.PoleVaultPlantTime * (1 - _plantProgress) + Rules.PoleVaultReach
        : _tipX;

    /// <summary>Current x of the tip of the pole.</summary>
    public double TipX => State is PoleVaultState.Ready or PoleVaultState.Approach or PoleVaultState.Planting
        ? CurrentAthlete.X + Rules.PoleVaultReach : _tipX;

    /// <summary>Height of the tip above the ground: it rides high during the run-up and comes down while planting.</summary>
    public double TipHeight => State is PoleVaultState.Ready or PoleVaultState.Approach or PoleVaultState.Planting
        ? Rules.PoleVaultCarryTipHeight * (1 - _plantProgress) : 0;

    /// <summary>Height of the hands on the pole during the run-up and the plant.</summary>
    public double HandHeight => Rules.PoleVaultCarryHandHeight + (Rules.PoleVaultPlantHandHeight - Rules.PoleVaultCarryHandHeight) * _plantProgress;

    /// <summary>Signed distance from the centre of the box to where the tip came down (valid once planted).</summary>
    public double PlantError => _plantError;

    public bool PerfectPlant => PolePlanted && Math.Abs(_plantError) <= Rules.PoleVaultPerfectPlant + 1e-9;

    /// <summary>Seconds since the plant; the pole stands upright at <see cref="Rules.PoleVaultTopTime"/>.</summary>
    public double SwingTime => _swingTime;

    /// <summary>Seconds from the top at which he let go (negative: early); valid from the flight on.</summary>
    public double ReleaseError => _releaseError;

    /// <summary>Angle of the pole with the ground in degrees: 90 is upright, the moment to let go.</summary>
    public double PoleAngle => PoleAngleAt(_swingTime);

    /// <summary>How bent the pole is (0 straight .. 1 fully loaded); it straightens as it stands up.</summary>
    public double PoleBend => State == PoleVaultState.Swing && _swingTime < Rules.PoleVaultTopTime
        ? Math.Sin(Math.PI * _swingTime / Rules.PoleVaultTopTime) : 0;

    /// <summary>Top hand on the pole while swinging (world metres).</summary>
    public (double X, double Y) Grip => GripAt(_swingTime);

    /// <summary>Bar this vault clears, taps included; valid from the flight on.</summary>
    public double VaultHeight => _height;

    /// <summary>Extra height tapped in so far.</summary>
    public double TapBoost => _tapBoost;

    /// <summary>Seconds since he let go of the pole (it topples back while he flies).</summary>
    public double TimeSinceRelease => State is PoleVaultState.Flight or PoleVaultState.Landed or PoleVaultState.Missed ? _flightTime : 0;

    /// <summary>True while he is still going up after letting go: the RUN taps count here.</summary>
    public bool Rising => State == PoleVaultState.Flight && _flightTime < Rules.PoleVaultRiseTime;

    /// <summary>True when he ends up on the mat (rather than on the runway).</summary>
    public bool OnMat => State == PoleVaultState.Landed || (State == PoleVaultState.Missed && _checkedBar);

    public override double? FlightHeight => State is PoleVaultState.Swing or PoleVaultState.Flight
        ? Math.Clamp(CurrentAthlete.Y / 5.0, 0, 1) : null;

    private static double PoleAngleAt(double t)
    {
        double a0 = Rules.PoleVaultPlantAngle;
        return a0 + (90 - a0) * t / Rules.PoleVaultTopTime;
    }

    private (double X, double Y) GripAt(double t)
    {
        double u = Math.Min(1, t / Rules.PoleVaultTopTime);
        double chord = Rules.PoleVaultGripLength * (1 - 0.25 * Math.Sin(Math.PI * u));
        double a = PoleAngleAt(t) * Math.PI / 180.0;
        return (_tipX - chord * Math.Cos(a), chord * Math.Sin(a));
    }

    protected override void BeginAttempt(Athlete a)
    {
        State = PoleVaultState.Ready;
        ShowAngle = false;
        Angle = 0;
        BarFallen = false;
        BarFallAnim = 0;
        _plantProgress = 0;
        _tipX = 0;
        _plantError = 0;
        _swingTime = 0;
        _releaseError = 0;
        _height = 0;
        _tapBoost = 0;
        _releaseX = _releaseY = 0;
        _flightTime = 0;
        _fallDuration = 0;
        _checkedBar = false;
        _dropping = false;
        a.Rotation = 0;
        a.Pose = Pose.Idle;
    }

    protected override void TickAttempt(double dt, Athlete a, ButtonEdges e)
    {
        switch (State)
        {
            case PoleVaultState.Ready:
                // Nothing moves until a RUN button is pressed; the action button on the mark is ignored.
                if (e.AnyRunPressed)
                {
                    State = PoleVaultState.Approach;
                    StartAutoRun(a);
                }
                break;

            case PoleVaultState.Approach:
                if (e.ActionHeld && a.Runner.SpeedCm > 0)
                {
                    State = PoleVaultState.Planting;
                    goto case PoleVaultState.Planting;
                }
                // let go before the tip touched: it goes back up and he may try again further on
                _plantProgress = Math.Max(0, _plantProgress - dt / Rules.PoleVaultPlantTime);
                AutoRunStep(a, dt, Rules.PoleVaultRunSpeed);
                if (a.X >= Rules.PoleVaultCrashX) RunPast(a);
                break;

            case PoleVaultState.Planting:
                if (!e.ActionHeld)
                {
                    State = PoleVaultState.Approach;
                    goto case PoleVaultState.Approach;
                }
                _plantProgress = Math.Min(1, _plantProgress + dt / Rules.PoleVaultPlantTime);
                AutoRunStep(a, dt, Rules.PoleVaultRunSpeed);
                if (_plantProgress >= 1 - 1e-9) Plant(a);
                else if (a.X >= Rules.PoleVaultCrashX) RunPast(a);
                break;

            case PoleVaultState.Swing:
                // The release counts where the vaulter was when the button came up (before this tick's swing).
                if (!e.ActionHeld)
                {
                    Release(a);
                    break;
                }
                _swingTime += dt;
                PlaceOnPole(a);
                if (_swingTime >= Rules.PoleVaultTopTime + Rules.PoleVaultHoldLimit) HeldTooLong(a);
                break;

            case PoleVaultState.Flight:
                Fly(a, dt, e);
                break;

            case PoleVaultState.Landed:
            case PoleVaultState.Missed:
                TickAfterAttempt(dt, a);
                break;
        }
    }

    protected override void TickAfterAttempt(double dt, Athlete a)
    {
        if (BarFallen) BarFallAnim = Math.Min(1, BarFallAnim + dt * 1.4);
        if (State is PoleVaultState.Landed or PoleVaultState.Missed && PolePlanted) _flightTime += dt;
        if (_dropping)
        {
            // came back down with the pole: he drops onto the runway
            a.Y = Math.Max(0, a.Y - 9.0 * dt);
            a.X = Math.Max(Rules.PoleVaultBoxX - 2.2, a.X - 5.0 * dt);
            a.Rotation *= 0.85;
            if (a.Y <= 0)
            {
                _dropping = false;
                a.Rotation = 0;
                a.Pose = Pose.Fall;
                Cue(AudioCue.SfxLand);
            }
        }
    }

    /// <summary>The tip reached the ground: in the box the vault begins, anywhere else the pole slips.</summary>
    private void Plant(Athlete a)
    {
        _plantProgress = 1;
        _tipX = a.X + Rules.PoleVaultReach;
        _plantError = _tipX - Rules.PoleVaultBoxX;
        if (Math.Abs(_plantError) > Rules.PoleVaultBoxHalfWidth + 1e-9)
        {
            // missed the box: the pole skids away and he stumbles to a stop
            State = PoleVaultState.Missed;
            a.Runner.SpeedCm = 0;
            a.Pose = Pose.Stumble;
            Cue(AudioCue.SfxHurdleHit);
            CompleteAttempt(Attempt.Fouled, 2.2);
            return;
        }
        State = PoleVaultState.Swing;
        _swingTime = 0;
        ShowAngle = true;
        a.Runner.SpeedCm = 0;
        a.Pose = Pose.Lift;
        PlaceOnPole(a);
        Cue(AudioCue.SfxJump);
    }

    /// <summary>
    /// Puts the body on the pole: hanging under the top hand at the plant, trailing behind it while the pole
    /// is bent and upside down over the hand when it stands upright.
    /// </summary>
    private void PlaceOnPole(Athlete a)
    {
        var (gx, gy) = GripAt(_swingTime);
        double u = Math.Min(1, _swingTime / Rules.PoleVaultTopTime);
        double s = u * u * (3 - 2 * u);
        double arm = 1.0 - 0.2 * s;                    // hip to top hand
        double psi = (-90 - 180 * s) * Math.PI / 180.0; // below -> behind -> above the hand
        a.X = gx + arm * Math.Cos(psi);
        a.Y = Math.Max(0, gy + arm * Math.Sin(psi) - Rules.PoleVaultHipHeight);
        a.Rotation = -180 * s;                         // rocks back until the feet point at the sky
        a.AnimPhase = u;
        a.Pose = Pose.Lift;
        Angle = PoleAngle;
    }

    /// <summary>Button released on the pole: the height is decided here, the taps can only add to it.</summary>
    private void Release(Athlete a)
    {
        State = PoleVaultState.Flight;
        ShowAngle = false;
        _releaseError = _swingTime - Rules.PoleVaultTopTime;
        _height = Rules.PoleVaultHeight(_plantError, _releaseError);
        _tapBoost = 0;
        _releaseX = a.X;
        _releaseY = a.Y;
        _flightTime = 0;
        _checkedBar = false;
        a.Pose = Pose.Flop;
        Cue(AudioCue.SfxThrow);
    }

    /// <summary>Feet height at the top of the flight: the body centre passes the bar with the clearance to spare.</summary>
    private double PeakY => Math.Max(Rules.PoleVaultMatHeight + 0.4, _height + BodyClearance - Rules.PoleVaultHipHeight);

    /// <summary>
    /// How far over the bar the body passes: the whole clearance on a valid vault, none on one that takes the
    /// bar with it (it fades in over the last 10 cm so a tap that saves the vault does not make him jump).
    /// Cosmetic: the result depends only on the height.
    /// </summary>
    private double BodyClearance => Rules.PoleVaultBodyClearance * Math.Clamp((_height - BarHeight + 0.1) / 0.1, 0, 1);

    private void Fly(Athlete a, double dt, ButtonEdges e)
    {
        if (_flightTime < Rules.PoleVaultRiseTime && e.AnyRunPressed && _tapBoost < Rules.PoleVaultTapCap - 1e-9)
        {
            _tapBoost = Math.Min(Rules.PoleVaultTapCap, _tapBoost + Rules.PoleVaultTapBoost);
            _height = Rules.PoleVaultHeight(_plantError, _releaseError) + _tapBoost;
        }
        _flightTime += dt;
        if (_flightTime < Rules.PoleVaultRiseTime)
        {
            double p = _flightTime / Rules.PoleVaultRiseTime;
            a.X = _releaseX + (0 - _releaseX) * p;
            a.Y = _releaseY + (PeakY - _releaseY) * Math.Sin(p * Math.PI / 2);
            a.Rotation = -180 + 90 * p;     // the feet go over first; he is lying flat over the bar at the top
            a.AnimPhase = 0.3 * p;
        }
        else
        {
            if (!_checkedBar)
            {
                _checkedBar = true;
                _fallDuration = Math.Max(0.45, Math.Sqrt(2 * Math.Max(0.1, PeakY) / Ballistics.G) * 0.85);
                // well under the bar he flies beneath it; close to it he takes it with him
                if (_height < BarHeight - 1e-9 && _height > BarHeight - 1.2) KnockBar();
            }
            double q = Math.Min(1, (_flightTime - Rules.PoleVaultRiseTime) / _fallDuration);
            a.X = Rules.PoleVaultLandingX * q;
            a.Y = PeakY * (1 - q * q);
            a.Rotation = -90;               // falls flat on his back
            a.AnimPhase = 0.3 + 0.7 * q;
            if (q >= 1)
            {
                a.Y = 0;
                a.Rotation = 0;
                if (_height >= BarHeight - 1e-9) Clear(a);
                else Miss(a);
            }
        }
        if (BarFallen) BarFallAnim = Math.Min(1, BarFallAnim + dt * 1.4);
    }

    private void KnockBar()
    {
        BarFallen = true;
        Cue(AudioCue.SfxBarFall);
    }

    private void Clear(Athlete a)
    {
        State = PoleVaultState.Landed;
        a.Pose = Pose.Celebrate;
        int p = a.PlayerIndex;
        double cleared = _bar[p];
        _bar[p] = Rules.Snap(_bar[p] + Rules.PoleVaultBarStep);
        Cue(AudioCue.SfxLand);
        if (PerfectPlant)
        {
            // the mole pops out of the box: 1000 points, doubled for every perfect vault in a row
            long bonus = Math.Min(Rules.PoleVaultMoleBonusCap, (long)Rules.BonusPoints << _perfectStreak[p]);
            _perfectStreak[p]++;
            AwardBonus(p, bonus, "mole", Rules.PoleVaultBoxX, 0);
        }
        else
        {
            _perfectStreak[p] = 0;
        }
        CompleteAttempt(Attempt.Of(cleared), 2.4);
    }

    private void Miss(Athlete a)
    {
        State = PoleVaultState.Missed;
        a.Pose = Pose.Fall;
        Cue(AudioCue.SfxLand);
        CompleteAttempt(Attempt.Fouled, 2.2);
    }

    /// <summary>Never planted: he runs onto the box and trips over it.</summary>
    private void RunPast(Athlete a)
    {
        State = PoleVaultState.Missed;
        a.X = Math.Min(a.X, Rules.PoleVaultCrashX);
        _tipX = a.X + Rules.PoleVaultReach; // the pole is dropped where it was
        a.Runner.SpeedCm = 0;
        a.Pose = Pose.Fall;
        Cue(AudioCue.SfxHurdleHit);
        CompleteAttempt(Attempt.Fouled, 2.2);
    }

    /// <summary>Never let go: the pole falls back towards the runway and takes him with it.</summary>
    private void HeldTooLong(Athlete a)
    {
        State = PoleVaultState.Missed;
        ShowAngle = false;
        _dropping = true;
        a.Pose = Pose.Stumble;
        CompleteAttempt(Attempt.Fouled, 2.4);
    }

    protected override void OnAttemptCompleted(Athlete a, Attempt result)
    {
        a.Runner.Locked = false;
        if (result.Foul)
        {
            _misses[a.PlayerIndex]++;
            _perfectStreak[a.PlayerIndex] = 0;
        }
    }

    /// <summary>Only an untouched attempt times out: once RUN is pressed the run-up ends by itself within seconds.</summary>
    protected override bool AttemptIsIdle => State == PoleVaultState.Ready;

    public override void AddChecksum(ref StateHash h)
    {
        base.AddChecksum(ref h);
        h.Add((int)State);
        foreach (var b in _bar) h.Add(b);
        foreach (var m in _misses) h.Add(m);
        foreach (var s in _perfectStreak) h.Add(s);
        h.Add(_plantProgress);
        h.Add(_tipX);
        h.Add(_plantError);
        h.Add(_swingTime);
        h.Add(_releaseError);
        h.Add(_height);
        h.Add(_tapBoost);
        h.Add(_releaseX);
        h.Add(_releaseY);
        h.Add(_flightTime);
        h.Add(_fallDuration);
        h.Add(_checkedBar);
        h.Add(_dropping);
        h.Add(BarFallen);
        h.Add(BarFallAnim);
        h.Add(Angle);
    }
}
