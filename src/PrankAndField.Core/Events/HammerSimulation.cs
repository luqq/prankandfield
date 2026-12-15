namespace PrankAndField.Core.Events;

public enum HammerState
{
    Ready,      // waiting for a RUN press
    Spinning,
    Aiming,     // THROW held: the direction is set, the angle climbs until the button is released
    Flight,
    Landed,
    Fouled,
}

/// <summary>
/// Hammer throw, played like the 1983 arcade: "PRESS RUN AND RELEASE. PRESS THROW AT PROPER POSITION. HOLD TO
/// DETERMINE ANGLE OF THROW". One RUN press starts the spin, which accelerates by itself: the longer you turn,
/// the farther the ball goes, but ten revolutions make the athlete dizzy. Pressing THROW fixes the direction
/// (the ball glows red while it points into the sector) and holding it raises the angle from zero; letting go
/// throws, 45 degrees being the best. A hammer that lands outside the sector lines is a foul, and so is a
/// press with the ball behind the thrower.
/// </summary>
public sealed class HammerSimulation : FieldEventSimulation
{
    /// <summary>Heading of the ball when the attempt starts: resting behind the thrower.</summary>
    public const double StartHeading = 180;

    private double _flightTime;
    private double _flightDuration;
    private double _foulTimer;

    public HammerSimulation(int round, IReadOnlyList<Athlete> athletes, Rng rng)
        : base(EventKind.HammerThrow, round, athletes, rng)
    {
    }

    protected override double StartX => 0;

    public HammerState State { get; private set; }

    /// <summary>
    /// Hammer direction in degrees: 0 = towards the sector (right), 90 = towards the camera (down).
    /// Grows without wrapping while spinning; <see cref="WrapDeg"/> gives the offset from straight ahead.
    /// </summary>
    public double HammerHeading { get; private set; }

    /// <summary>Turns made since the spin started, including the fraction of the current one (frozen at the release).</summary>
    public double Revolutions { get; private set; }

    /// <summary>Whole turns completed so far (the HUD counter and the dizzy limit).</summary>
    public int SpinsCompleted { get; private set; }

    /// <summary>Current spin speed in revolutions per second.</summary>
    public double SpinSpeed => Rules.HammerSpinSpeed(Revolutions);

    /// <summary>True while the ball points into the sector (drawn red): a press now is a fair throw.</summary>
    public bool InReleaseArc => Math.Abs(WrapDeg(HammerHeading)) <= Rules.HammerSectorArc;

    /// <summary>True while the ball is in front of the thrower: a press flies, though outside the sector it lands foul.</summary>
    public bool InFrontHalf => Math.Abs(WrapDeg(HammerHeading)) <= Rules.HammerFoulArc;

    /// <summary>
    /// Direction of the throw in degrees off the centre of the sector (positive = towards the camera), fixed
    /// when THROW is pressed; beyond <see cref="Rules.HammerSectorArc"/> the hammer lands outside the lines.
    /// </summary>
    public double ThrowHeading { get; private set; }

    /// <summary>Angle the hammer left at (the meter is frozen here during the flight).</summary>
    public double ReleaseAngle { get; private set; }

    /// <summary>True when the hammer in flight (or just landed) is outside the sector.</summary>
    public bool OutOfSector => Math.Abs(ThrowHeading) > Rules.HammerSectorArc;

    public double HammerX { get; private set; }
    public double HammerY { get; private set; }
    public double Distance { get; private set; }

    /// <summary>The SPEED bar fills up as the spin accelerates; it is nearly full at the dizzy limit.</summary>
    public override double SpeedReadout(int playerIndex) => SpinSpeed * 700;

    public override double? FlightHeight => State == HammerState.Flight ? Math.Clamp(HammerY / Math.Max(3, Distance * 0.22), 0, 1) : null;

    protected override void BeginAttempt(Athlete a)
    {
        State = HammerState.Ready;
        ShowAngle = false;
        Angle = 0;
        HammerHeading = StartHeading;
        SpinsCompleted = 0;
        Revolutions = 0;
        HammerX = 0;
        HammerY = 0;
        Distance = 0;
        ThrowHeading = 0;
        ReleaseAngle = 0;
        a.Pose = Pose.Idle;
        a.Rotation = 0;
    }

    protected override void TickAttempt(double dt, Athlete a, ButtonEdges e)
    {
        switch (State)
        {
            case HammerState.Ready:
                if (e.AnyRunPressed)
                {
                    State = HammerState.Spinning;
                    a.Pose = Pose.Spin;
                    Cue(AudioCue.SfxSpin);
                }
                break;

            case HammerState.Spinning:
                {
                    // The press is judged where the ball was when the button went down (before this tick's
                    // turn), so the direction is the one the player saw.
                    if (e.ActionPressed)
                    {
                        if (InFrontHalf) Aim();
                        else WrongDirection(a);
                        break;
                    }

                    int before = SpinsCompleted;
                    HammerHeading += SpinSpeed * 360 * dt;
                    Revolutions = (HammerHeading - StartHeading) / 360.0;
                    a.Rotation = HammerHeading;
                    SpinsCompleted = (int)Math.Floor(Revolutions);
                    if (SpinsCompleted > before)
                    {
                        Cue(AudioCue.SfxSpin);
                        if (SpinsCompleted >= Rules.HammerMaxSpins)
                        {
                            Dizzy(a);
                            break;
                        }
                    }
                }
                break;

            case HammerState.Aiming:
                // The thrower holds the ball where the press caught it while the angle climbs.
                Angle = Math.Min(Rules.HammerAngleMax, Angle + Rules.HammerAngleRate * dt);
                if (!e.ActionHeld || Angle >= Rules.HammerAngleMax) Throw(a);
                break;

            case HammerState.Flight:
                {
                    _flightTime += dt;
                    double p = Math.Min(1, _flightTime / _flightDuration);
                    HammerX = Distance * p;
                    HammerY = 4 * Math.Max(3, Distance * 0.22) * p * (1 - p);
                    // The thrower stands still in the circle, facing the sector.
                    a.Rotation = 0;
                    a.Pose = _flightTime < 0.6 ? Pose.Release : Pose.Idle;
                    if (p >= 1)
                    {
                        HammerY = 0;
                        State = HammerState.Landed;
                        Cue(AudioCue.SfxLand);
                        if (OutOfSector)
                        {
                            Cue(AudioCue.SfxWhistle);
                            CompleteAttempt(Attempt.Fouled, 2.4);
                        }
                        else CompleteAttempt(Attempt.Of(Distance), 2.4);
                    }
                }
                break;

            case HammerState.Fouled:
                _foulTimer -= dt;
                if (_foulTimer <= 0) CompleteAttempt(Attempt.Fouled);
                break;
        }
    }

    /// <summary>THROW pressed with the ball in front: the direction is this one, the angle starts at zero.</summary>
    private void Aim()
    {
        State = HammerState.Aiming;
        ThrowHeading = WrapDeg(HammerHeading);
        ShowAngle = true;
        Angle = 0;
    }

    private void Throw(Athlete a)
    {
        State = HammerState.Flight;
        _flightTime = 0;
        ReleaseAngle = Angle;
        double luck = Rng.Range(0.97, 1.03);
        Distance = Math.Min(99.99, Rules.HammerDistance(Revolutions, luck) * Rules.HammerAngleFactor(Angle));
        _flightDuration = 1.4 + Distance * 0.02;
        HammerHeading = 0;
        a.Rotation = 0;
        a.Pose = Pose.Release;
        Cue(AudioCue.SfxThrow);
    }

    protected override void TickAfterAttempt(double dt, Athlete a)
    {
        if (State != HammerState.Landed) return;
        a.Rotation = 0;
        a.Pose = !OutOfSector && Rules.Qualifies(Kind, Round, Distance) ? Pose.Celebrate : Pose.Idle;
    }

    private void WrongDirection(Athlete a)
    {
        State = HammerState.Fouled;
        _foulTimer = 1.2;
        a.Rotation = 0;
        a.Pose = Pose.Fall;
        ShowBanner(BannerKind.WrongDirection, 0, a.PlayerIndex, 1.2);
        Cue(AudioCue.SfxWhistle);
    }

    private void Dizzy(Athlete a)
    {
        State = HammerState.Fouled;
        _foulTimer = 1.5;
        a.Rotation = 0;
        a.Pose = Pose.Dizzy;
        ShowBanner(BannerKind.Dizzy, 0, a.PlayerIndex, 1.5);
        Cue(AudioCue.SfxWhistle);
    }

    public override void AddChecksum(ref StateHash h)
    {
        base.AddChecksum(ref h);
        h.Add((int)State);
        h.Add(HammerHeading);
        h.Add(Revolutions);
        h.Add(ThrowHeading);
        h.Add(ReleaseAngle);
        h.Add(Angle);
        h.Add(Distance);
        h.Add(_flightTime);
        h.Add(_foulTimer);
    }

    public static double WrapDeg(double deg)
    {
        deg %= 360;
        if (deg > 180) deg -= 360;
        if (deg < -180) deg += 360;
        return deg;
    }
}
