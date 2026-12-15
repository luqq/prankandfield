namespace PrankAndField.Core.Events;

public enum TripleJumpState
{
    Approach,
    Rising,     // button held: angle counts up, athlete frozen at take-off
    Flight,
    Contact,    // on the ground between phases: press for the next one
    Landed,
}

/// <summary>
/// Triple jump: run up, press before the board for the hop, then press again as the feet touch the ground
/// for the step and the jump. Each press is held to set that phase's angle; a late press costs speed.
/// The mark is measured from the board to the final landing. As in the arcade the phases want rising
/// angles (about 35, 41 and 45 degrees), and exactly those three bring a hidden 3000-point visitor.
/// </summary>
public sealed class TripleJumpSimulation : FieldEventSimulation
{
    private readonly double?[] _landings = new double?[3];
    private double _flightTime;
    private double _flightDuration;
    private double _speed;
    private double _takeoffX;
    private double _phaseDistance;
    private double _contactTimer;
    private bool _foulJump;
    private readonly double[] _angles = new double[3];

    public TripleJumpSimulation(int round, IReadOnlyList<Athlete> athletes, Rng rng)
        : base(EventKind.TripleJump, round, athletes, rng)
    {
    }

    protected override double StartX => 0;

    public TripleJumpState State { get; private set; }
    public double BoardX => Rules.TripleJumpBoard;
    public double PitStart => BoardX + Rules.TripleJumpPitStart;

    /// <summary>0 = hop, 1 = step, 2 = jump.</summary>
    public int JumpPhase { get; private set; }

    /// <summary>Where each phase landed (metres from the start), once it did.</summary>
    public IReadOnlyList<double?> Landings => _landings;

    /// <summary>Take-off angle of each phase launched so far in this attempt (0 until it is).</summary>
    public IReadOnlyList<double> Angles => _angles;

    /// <summary>True once this attempt's three angles called the hidden visitor.</summary>
    public bool SecretFound { get; private set; }

    /// <summary>Phases launched without a press in time.</summary>
    public int LateTakeoffs { get; private set; }

    /// <summary>Fraction of the contact window left while on the ground between phases.</summary>
    public double ContactLeft => State == TripleJumpState.Contact ? Math.Clamp(_contactTimer / Rules.TripleJumpContactWindow, 0, 1) : 0;

    public override double? FlightHeight => State == TripleJumpState.Flight ? Math.Clamp(CurrentAthlete.Y / 1.6, 0, 1) : null;

    protected override void BeginAttempt(Athlete a)
    {
        State = TripleJumpState.Approach;
        ShowAngle = false;
        Angle = 0;
        JumpPhase = 0;
        LateTakeoffs = 0;
        _foulJump = false;
        SecretFound = false;
        Array.Fill(_landings, null);
        Array.Fill(_angles, 0);
    }

    protected override void TickAttempt(double dt, Athlete a, ButtonEdges e)
    {
        switch (State)
        {
            case TripleJumpState.Approach:
                RunStep(a, e, dt);
                if (e.ActionPressed && a.Runner.SpeedCm > 0)
                {
                    double gap = BoardX - a.X;
                    _foulJump = gap < -Rules.LongJumpFoulTolerance;
                    _speed = a.Runner.SpeedMetersPerSecond;
                    a.Runner.Locked = true;
                    BeginRising(a);
                }
                else if (a.X > BoardX + Rules.TripleJumpOvershoot)
                {
                    a.Pose = Pose.Stumble;
                    a.Runner.SpeedCm = 0;
                    CompleteAttempt(Attempt.Fouled);
                }
                break;

            case TripleJumpState.Rising:
                Angle = Math.Min(90, Angle + Rules.AngleRateUp * dt);
                if (!e.ActionHeld || Angle >= 90) Launch(a);
                break;

            case TripleJumpState.Flight:
                {
                    _flightTime += dt;
                    double p = Math.Min(1, _flightTime / _flightDuration);
                    a.X = _takeoffX + _phaseDistance * p;
                    a.Y = 4 * Math.Max(0.5, _phaseDistance * 0.18) * p * (1 - p);
                    a.Pose = JumpPhase < 2 ? (p < 0.6 ? Pose.Jump : Pose.Land) : (p < 0.7 ? Pose.Fly : Pose.Land);
                    if (p >= 1)
                    {
                        TouchDown(a);
                        // a press on the very tick the feet touch the ground counts for the next phase
                        if (State == TripleJumpState.Contact && e.ActionPressed) BeginRising(a);
                    }
                }
                break;

            case TripleJumpState.Contact:
                _contactTimer -= dt;
                if (e.ActionPressed)
                {
                    BeginRising(a);
                }
                else if (_contactTimer <= 0)
                {
                    // Too late: a flat, slow bounce into the next phase.
                    LateTakeoffs++;
                    _speed *= Rules.TripleJumpLateSpeedKept / Rules.TripleJumpSpeedKept;
                    Angle = Rules.TripleJumpLateAngle;
                    ShowAngle = false;
                    Launch(a);
                }
                break;
        }
    }

    private void BeginRising(Athlete a)
    {
        State = TripleJumpState.Rising;
        ShowAngle = true;
        Angle = 0;
        a.Pose = Pose.Jump;
        Cue(AudioCue.SfxJump);
    }

    private void Launch(Athlete a)
    {
        _takeoffX = a.X; // whether the press came in time or the window ran out, the phase starts where the feet are
        State = TripleJumpState.Flight;
        _angles[JumpPhase] = Angle;
        _flightTime = 0;
        _phaseDistance = Rules.TripleJumpPhaseDistance(JumpPhase, _speed, Angle);
        if (_foulJump) _phaseDistance *= 0.9;
        _flightDuration = 0.45 + 0.07 * _phaseDistance;
    }

    private void TouchDown(Athlete a)
    {
        a.Y = 0;
        _landings[JumpPhase] = a.X;
        Cue(AudioCue.SfxLand);
        if (JumpPhase == 2)
        {
            State = TripleJumpState.Landed;
            a.Pose = Pose.Land;
            double mark = a.X - BoardX;
            if (_foulJump || mark < Rules.TripleJumpPitStart) CompleteAttempt(Attempt.Fouled);
            else
            {
                CompleteAttempt(Attempt.Of(mark));
                if (LateTakeoffs == 0 && SecretAngles())
                {
                    // 35, 41 and 45 degrees, in that order: the arcade's flying visitor and its 3000 points
                    SecretFound = true;
                    AwardBonus(a.PlayerIndex, Rules.TripleJumpSecretPoints, "ufo", a.X - 4, 7);
                }
            }
            return;
        }
        JumpPhase++;
        _speed *= Rules.TripleJumpSpeedKept;
        State = TripleJumpState.Contact;
        _contactTimer = Rules.TripleJumpContactWindow;
        ShowAngle = false;
        a.Pose = Pose.Land;
    }

    private bool SecretAngles()
    {
        for (int i = 0; i < 3; i++)
        {
            if (Math.Abs(_angles[i] - Rules.TripleJumpBestAngle(i)) > Rules.TripleJumpSecretTolerance + 1e-9) return false;
        }
        return true;
    }

    protected override void OnAttemptCompleted(Athlete a, Attempt result) => a.Runner.Locked = false;

    protected override void TickAfterAttempt(double dt, Athlete a)
    {
        if (State != TripleJumpState.Landed) return;
        var at = AttemptsFor(a.PlayerIndex)[CurrentTry - 1];
        a.Pose = at.Mark is double m && Rules.Qualifies(Kind, Round, m) ? Pose.Celebrate : (at.Foul ? Pose.Stumble : Pose.Idle);
    }

    public override void AddChecksum(ref StateHash h)
    {
        base.AddChecksum(ref h);
        h.Add((int)State);
        h.Add(JumpPhase);
        h.Add(LateTakeoffs);
        h.Add(_flightTime);
        h.Add(_flightDuration);
        h.Add(_speed);
        h.Add(_takeoffX);
        h.Add(_phaseDistance);
        h.Add(_contactTimer);
        h.Add(_foulJump);
        h.Add(Angle);
        h.Add(SecretFound);
        foreach (var l in _landings) h.Add(l);
        foreach (double g in _angles) h.Add(g);
    }
}
