namespace PrankAndField.Core.Events;

public enum HighJumpState
{
    Ready,      // on the mark: one press of a RUN button starts the run-up
    Approach,   // automatic run-up at a fixed speed
    Airborne,   // off the ground: JUMP lowers the angle, RUN adds height
    Landed,     // on the mat with the bar still up
    Missed,     // bar down, fell short or ran into the uprights
}

/// <summary>
/// High jump, played like the 1983 arcade: "PUSH RUN AND RELEASE. HIT JUMP AT PROPER POSITION. CHANGE ANGLE OF
/// JUMP BY USING JUMP BUTTON AS OFTEN AS YOU LIKE". One RUN press and the athlete runs up by himself at a fixed
/// speed. JUMP takes him off straight up: the angle meter starts at 90 and counts down for as long as the button
/// is held, during the whole flight, and the lower it is the more of the jump goes forwards instead of upwards.
/// Tapping the RUN buttons in the air raises the speed, and with it the height. So the nearer the bar he takes
/// off, the less angle he has to spend and the higher he goes; too near and he comes down on the bar. The bar
/// rises <see cref="Rules.HighJumpBarStep"/> after every valid jump and stays after a miss.
/// </summary>
public sealed class HighJumpSimulation : FieldEventSimulation
{
    private readonly double[] _bar = new double[2];
    private readonly int[] _misses = new int[2];
    private double _takeoffX;
    private double _airTime;
    private double _peak;
    private double _turn;
    private bool _crossedBar;
    private bool _flew;

    public HighJumpSimulation(int round, IReadOnlyList<Athlete> athletes, Rng rng)
        : base(EventKind.HighJump, round, athletes, rng)
    {
        for (int i = 0; i < 2; i++) _bar[i] = QualifyingMark;
    }

    protected override double StartX => Rules.HighJumpApproachStart;

    public HighJumpState State { get; private set; }

    /// <summary>Height of the bar for the athlete jumping now (each player has his own bar).</summary>
    public double BarHeight => _bar[CurrentAthlete.PlayerIndex];
    public double BarHeightFor(int playerIndex) => _bar[playerIndex];

    /// <summary>Misses so far in this event, per player.</summary>
    public int MissesFor(int playerIndex) => _misses[playerIndex];

    public bool BarFallen { get; private set; }

    /// <summary>0 while the bar is up, growing to 1 as it tumbles onto the mat.</summary>
    public double BarFallAnim { get; private set; }

    /// <summary>Where the jumper left the ground (metres from the bar plane); valid once airborne.</summary>
    public double TakeoffX => _takeoffX;

    /// <summary>
    /// How far the body has turned over, 0..1: upright at take-off, lying level at the top of the jump (0.5),
    /// shoulders first onto the mat at 1. Stays at 1 after the landing.
    /// </summary>
    public double FlightProgress => _flew ? Math.Clamp(_turn / 2, 0, 1) : 0;

    /// <summary>Highest point the body centre has reached in the current jump.</summary>
    public double PeakHeight => Rules.HighJumpHipHeight + _peak;

    /// <summary>
    /// The highest bar this jump would have cleared: where the lowest part of the body passed the bar plane.
    /// Zero until he gets there (and for a jump that never does).
    /// </summary>
    public double ClearanceHeight { get; private set; }

    /// <summary>True when the jumper is over or on the mat (past the bar plane) rather than short of it.</summary>
    public bool OnMat => _flew && CurrentAthlete.X > 0;

    public override double? FlightHeight => State == HighJumpState.Airborne ? Math.Clamp(CurrentAthlete.Y / 1.5, 0, 1) : null;

    protected override void BeginAttempt(Athlete a)
    {
        State = HighJumpState.Ready;
        ShowAngle = false;
        Angle = Rules.HighJumpAngleStart;
        BarFallen = false;
        BarFallAnim = 0;
        _crossedBar = false;
        ClearanceHeight = 0;
        _flew = false;
        _airTime = 0;
        _peak = 0;
        _turn = 0;
        _takeoffX = Rules.HighJumpApproachStart;
        a.Pose = Pose.Idle;
    }

    protected override void TickAttempt(double dt, Athlete a, ButtonEdges e)
    {
        switch (State)
        {
            case HighJumpState.Ready:
                // Nothing moves until a RUN button is pressed; JUMP on the mark is ignored.
                if (e.AnyRunPressed)
                {
                    State = HighJumpState.Approach;
                    StartAutoRun(a);
                }
                break;

            case HighJumpState.Approach:
                // The press is honoured where the jumper was when the button went down (before this
                // tick's stride), so the take-off spot is the one the player saw.
                if (e.ActionPressed && a.Runner.SpeedCm > 0)
                {
                    TakeOff(a);
                    break;
                }
                AutoRunStep(a, dt, Rules.HighJumpRunSpeed);
                if (a.X > Rules.HighJumpCrashX) Crash(a); // ran into the uprights
                break;

            case HighJumpState.Airborne:
                Fly(a, dt, e);
                break;

            case HighJumpState.Landed:
            case HighJumpState.Missed:
                AdvanceBarFall(dt);
                break;
        }
    }

    protected override void TickAfterAttempt(double dt, Athlete a) => AdvanceBarFall(dt);

    private void AdvanceBarFall(double dt)
    {
        if (BarFallen) BarFallAnim = Math.Min(1, BarFallAnim + dt * 2);
    }

    /// <summary>JUMP pressed: he leaves the ground here, straight up, with the meter at 90.</summary>
    private void TakeOff(Athlete a)
    {
        State = HighJumpState.Airborne;
        ShowAngle = true;
        Angle = Rules.HighJumpAngleStart;
        _takeoffX = a.X;
        _airTime = 0;
        _peak = 0;
        _turn = 0;
        _crossedBar = false;
        _flew = true;
        // The runner stays locked: from here the SPEED bar is the power of the jump, which only the RUN
        // presses in the air can raise.
        a.Runner.Locked = true;
        a.Runner.SpeedCm = Rules.HighJumpRunSpeed;
        a.Pose = Pose.Jump;
        a.AnimPhase = 0;
        Cue(AudioCue.SfxJump);
    }

    private void Fly(Athlete a, double dt, ButtonEdges e)
    {
        // RUN presses in the air add speed (height) until the bar is behind him; JUMP held lowers the angle.
        if (!_crossedBar)
        {
            int presses = (e.Run1Pressed ? 1 : 0) + (e.Run2Pressed ? 1 : 0);
            if (presses > 0)
                a.Runner.SpeedCm = Math.Min(Rules.HighJumpMaxSpeed, a.Runner.SpeedCm + presses * Rules.HighJumpAirBoost);
        }
        if (e.ActionHeld) Angle = Math.Max(Rules.HighJumpAngleMin, Angle - Rules.HighJumpAngleRate * dt);

        _airTime += dt;
        double drive = Rules.HighJumpDrive(a.Runner.SpeedCm);
        double rad = Angle * Math.PI / 180.0;
        double vy = drive * Math.Sin(rad) - Ballistics.G * _airTime;
        double vx = Rules.HighJumpForward * drive * Math.Cos(rad);
        double x0 = a.X, y0 = a.Y;
        a.X = Math.Min(Rules.HighJumpMatEnd, x0 + vx * dt);
        a.Y = Math.Max(0, y0 + vy * dt);
        _peak = Math.Max(_peak, a.Y);

        // The body turns over with the climb: upright off the ground, level at the top, shoulders down after.
        _turn = Math.Clamp(Math.Max(_turn, 1 - vy / drive), 0, 2);
        a.AnimPhase = _turn / 2;
        a.Pose = _turn < 0.2 ? Pose.Jump : Pose.Flop;
        a.Rotation = _turn < 0.2 ? 0 : (_turn < 1 ? 90 * (_turn - 0.2) / 0.8 : 90 + 70 * (_turn - 1));

        if (!_crossedBar && x0 < 0 && a.X >= 0)
        {
            _crossedBar = true;
            double f = a.X > x0 ? -x0 / (a.X - x0) : 1;
            double bodyCentre = Rules.HighJumpHipHeight + y0 + (a.Y - y0) * f;
            ClearanceHeight = bodyCentre - Rules.HighJumpBodySag;
            if (!Rules.HighJumpClears(bodyCentre, BarHeight)) KnockBar();
        }
        AdvanceBarFall(dt);

        if (a.Y <= 0 && vy < 0)
        {
            a.Y = 0;
            a.Rotation = 0;
            _turn = 2;
            if (!_crossedBar)
            {
                // came down short of the bar; close enough and he falls onto it
                if (a.X > Rules.HighJumpFallOnBarX) KnockBar();
                Miss(a);
            }
            else if (BarFallen) Miss(a);
            else Clear(a);
        }
    }

    private void KnockBar()
    {
        BarFallen = true;
        Cue(AudioCue.SfxBarFall);
    }

    private void Clear(Athlete a)
    {
        State = HighJumpState.Landed;
        a.Pose = Pose.Celebrate;
        int p = a.PlayerIndex;
        double cleared = _bar[p];
        _bar[p] = Rules.Snap(_bar[p] + Rules.HighJumpBarStep);
        Cue(AudioCue.SfxLand);
        if (_misses[p] == 2 && CurrentTry == 3)
            AwardBonus(p, Rules.BonusPoints, "mole", -3.0, 0);
        CompleteAttempt(Attempt.Of(cleared), 2.4);
    }

    private void Miss(Athlete a)
    {
        State = HighJumpState.Missed;
        a.Pose = Pose.Fall;
        a.Runner.SpeedCm = 0;
        Cue(AudioCue.SfxLand);
        CompleteAttempt(Attempt.Fouled, 2.2);
    }

    /// <summary>Too close to the bar, jumping or not: the uprights stop him and the bar comes down.</summary>
    private void Crash(Athlete a)
    {
        State = HighJumpState.Missed;
        a.X = Math.Min(a.X, Rules.HighJumpCrashX);
        a.Runner.SpeedCm = 0;
        a.Pose = Pose.Fall;
        KnockBar();
        Cue(AudioCue.SfxHurdleHit);
        CompleteAttempt(Attempt.Fouled, 2.2);
    }

    protected override void OnAttemptCompleted(Athlete a, Attempt result)
    {
        a.Runner.Locked = false;
        // Every failed try counts, including one that timed out without a jump: two of them and a
        // clearance on the third summon the mole.
        if (result.Foul) _misses[a.PlayerIndex]++;
    }

    /// <summary>Only an untouched attempt times out: once RUN is pressed the run-up ends by itself within seconds.</summary>
    protected override bool AttemptIsIdle => State == HighJumpState.Ready;

    public override void AddChecksum(ref StateHash h)
    {
        base.AddChecksum(ref h);
        h.Add((int)State);
        foreach (var b in _bar) h.Add(b);
        foreach (var m in _misses) h.Add(m);
        h.Add(_takeoffX);
        h.Add(_airTime);
        h.Add(_peak);
        h.Add(_turn);
        h.Add(_crossedBar);
        h.Add(_flew);
        h.Add(ClearanceHeight);
        h.Add(BarFallen);
        h.Add(BarFallAnim);
        h.Add(Angle);
    }
}
