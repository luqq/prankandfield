namespace PrankAndField.Core;

/// <summary>
/// Qualifying standards and tunables. Round 1 of Track &amp; Field matches the arcade defaults
/// (100m 16.00, long jump 6.00, javelin 60.00, hurdles 14.50, hammer 73.00, high jump 2.30);
/// later rounds ramp up more gently than the Centuri board so the game stays fun on a keyboard.
/// The Hyper Sports rows follow the same spirit: a relaxed first round, then tougher standards.
/// </summary>
public static class Rules
{
    public const int MaxRound = 4;
    public const int TriesPerFieldEvent = 3;
    public const double FieldAttemptTimeout = 20;      // seconds before an idle attempt is fouled
    public const int FalseStartsAllowed = 2;
    public const int InitialChances = 1;
    public const long ExtraChanceEvery = 100_000;
    public const int BonusPoints = 1000;
    public const int WorldRecordBonus = 3000;
    public const int TieBonus = 1000;

    // --- Automatic run-ups (high jump, long horse) --------------------------------------
    // One RUN press starts the run; from then on the athlete runs by himself at the event's fixed speed
    // and the buttons add nothing, like the original arcades. The ramp from standing is only cosmetic.
    public const double AutoRunAcceleration = 2400;    // cm/s^2: the cruise speed is reached in about 0.4 s

    private static readonly double[][] Qualifying =
    [
        // round 1, 2, 3, 4+
        [16.00, 14.00, 13.00, 12.50], // 100 m dash (seconds)
        [6.00, 7.00, 7.50, 8.00],     // long jump (metres)
        [60.00, 70.00, 80.00, 85.00], // javelin (metres)
        [14.50, 13.50, 13.00, 12.50], // 110 m hurdles (seconds)
        [73.00, 78.00, 81.00, 85.00], // hammer (metres)
        [2.30, 2.34, 2.38, 2.40],     // high jump (metres)
        // Hyper Sports
        [32.00, 29.00, 27.50, 26.50], // 100 m swim (seconds)
        [14, 16, 17, 18],             // skeet shooting (hits out of 20)
        [8.50, 9.00, 9.30, 9.60],     // long horse (score out of 10)
        [30, 38, 44, 50],             // archery (points, six arrows of up to 10)
        [12.00, 14.50, 15.50, 16.00], // triple jump (metres; the arcade asks 12.00, 14.50 and 15.50)
        [150, 165, 180, 190],         // weightlifting (kilograms; the arcade asks 150, 165 and 180)
        [5.65, 5.80, 5.86, 5.90],     // pole vault (metres)
    ];

    public static double QualifyingMark(EventKind kind, int round)
    {
        if (round < 1) throw new ArgumentOutOfRangeException(nameof(round));
        var row = Qualifying[(int)kind];
        return row[Math.Min(round, row.Length) - 1];
    }

    /// <summary>True when <paramref name="mark"/> satisfies the qualifying standard of the event.</summary>
    public static bool Qualifies(EventKind kind, int round, double mark)
    {
        double q = QualifyingMark(kind, round);
        return kind.IsTimed() ? mark <= q + 1e-9 : mark >= q - 1e-9;
    }

    /// <summary>Whether mark a is better than mark b for the given event.</summary>
    public static bool IsBetter(EventKind kind, double a, double b) => kind.IsTimed() ? a < b - 1e-9 : a > b + 1e-9;

    /// <summary>Rounds a mark to the arcade precision: hundredths (seconds or metres).</summary>
    public static double Snap(double mark) => Math.Round(mark, 2, MidpointRounding.AwayFromZero);

    // --- Dash / hurdles -------------------------------------------------------------------
    public const double DashDistance = 100.0;
    public const double HurdlesDistance = 110.0;
    public const double FirstHurdle = 13.72;
    public const double HurdleSpacing = 9.14;
    public const int HurdleCount = 10;
    // A hurdle is cleared with one press of JUMP. The RUN buttons add nothing while the hurdler is in the air, so the race
    // is won on the ground between barriers: there every press is worth more than in the dash, the flight is short and a
    // clean jump costs the arcade's net 100 cm/s (300 lost at take-off, 200 back on landing). With the test bot a clean
    // heat at 7 taps/s runs about 14.1 s (round 1 asks 14.50), 8 taps/s about 12.7 (the dash takes 12.6 at that rhythm),
    // 10 taps/s about 10.8, and the pace tops out near 9.6 s, where the dash keeps going down to 8.3.
    public const double HurdleAirTime = 0.5;           // seconds off the ground (0.6 before: fewer locked ticks, more strides)
    public const double HurdleClearMin = 0.05;         // fraction of the arc where the barrier may be crossed safely: wider than the
    public const double HurdleClearMax = 0.95;         // old 0.1-0.9 so the shorter flight keeps about the same clean window
    public const double HurdleGraceDistance = 1.0;     // landing this close in front of a hurdle clips it (minor hit) instead of running into it
    public const double HurdleTakeoffPenalty = 300;    // cm/s lost when the jump begins (arcade figure)
    public const double HurdleLandingBoost = 200;      // cm/s given back on landing (arcade figure), never more than the take-off took
    public const double HurdleImpulseScale = 1.4;      // a RUN press between hurdles adds 140 cm/s instead of the dash's 100
    public const double HurdleMinorHitPenalty = 300;   // cm/s
    public const double HurdleMajorHitSpeed = 200;     // cm/s set on a full collision
    public const double StumbleDuration = 0.6;

    /// <summary>Fastest time the computer runner aims for in a heat, per timed event (seconds).</summary>
    public static double CpuBestTime(EventKind kind) => kind switch
    {
        EventKind.Dash100m => 9.6,
        EventKind.Hurdles110m => 12.6,
        EventKind.Swimming100m => 24.0,
        _ => 10.0,
    };

    // --- Long jump -------------------------------------------------------------------------
    public const double LongJumpBoard = 40.0;          // metres from start to the take-off board
    public const double LongJumpFoulTolerance = 0.0;   // foot past the board = foul
    public const double LongJumpPitStart = 1.0;        // metres past the board where the sand begins; landing short of it = foul
    public const double LongJumpOvershoot = 0.6;       // running this far past the board without jumping = foul
    public const double LongJumpBoardBonusZone = 0.3;  // metres before the board that give a speed bonus
    public const double LongJumpBoardBonus = 50;       // cm/s
    public const double MoleZone = 0.03;               // take-off within 3 cm of the board = mole bonus
    public const double AngleRateUp = 110;             // degrees per second while holding

    public const double LongJumpBestAngle = 42;        // the arcade's best take-off angle (the plain parabola would say 45)

    public static double LongJumpDistance(double speedMps, double angleDeg) =>
        Math.Max(0.5, 0.5 * Ballistics.Range(speedMps, angleDeg + (45 - LongJumpBestAngle)) + 2.0); // 9 m/s at 42 degrees ~ 6.1 m, 11.8 m/s ~ 9.0 m

    // --- Javelin ----------------------------------------------------------------------------
    // The thrower runs up, presses THROW before the line to plant his feet and keeps it held: a dial climbs
    // from 20 to 70 degrees and the javelin leaves his hand when the button is released, or by itself when
    // the dial tops out. The mark is measured from the foul line and nothing in flight changes it.
    // Hardened on 3/11 (the first cut was too easy): the run-up weighs more, the dial is faster and only a
    // release close to 45 gets the whole throw. With the test bot (it plants 0.6 m before the line, just after a
    // tap) letting go at 46: 6 taps/s ~50 m (out), 7 ~64 m (round 1), 8 ~72 m (round 2), 9 ~81 m (round 3),
    // 10 ~89 m (round 4), 11 ~98 m, 13 ~109 m. A run-up planted between taps or a metre early loses up to ~9 m,
    // so a steady 7.5-8 taps/s is what clears round 1 every time.
    public const double JavelinLine = 30.0;
    public const double JavelinArmSpeed = 8.5;         // m/s added by the arm (was 11: a jog could clear round 1)
    public const double JavelinRunFactor = 1.0;        // every m/s of run-up is a m/s of launch (was 0.75)
    public const double JavelinRangeFactor = 2.35;     // arcade scale on the ballistic range
    public const double JavelinBirdApex = 20.0;        // metres: higher than this hits the bird
    public const double JavelinAngleStart = 20;        // the dial starts here when the thrower plants: nobody throws flat
    public const double JavelinAngleMax = 70;          // ...and throws by itself when it gets here, so nobody parks at a bad angle
    public const double JavelinAngleRate = 75;         // degrees per second while holding (1.25 a frame, so the dial passes through 45 exactly): 45 comes 1/3 s after the plant, 70 at 2/3 s
    public const double JavelinBestAngle = 45;         // longest throw (the curve is symmetric around it: 20 and 70 throw the same)
    public const double JavelinAngleTolerance = 35;    // degrees off the best angle at which the technique would be worth nothing

    public static double JavelinLaunchSpeed(double runSpeedMps) => runSpeedMps * JavelinRunFactor + JavelinArmSpeed;

    /// <summary>
    /// Share of the ballistic range a release at this angle keeps: 1 at 45, 0.98 five degrees off, 0.92 ten off,
    /// 0.49 at either end of the dial. Multiplied by sin(2a) of the range itself the ends throw about a third of the best.
    /// </summary>
    public static double JavelinAngleEfficiency(double angleDeg)
    {
        double d = (angleDeg - JavelinBestAngle) / JavelinAngleTolerance;
        return Math.Max(0.05, 1 - d * d);
    }

    public static double JavelinDistance(double launchSpeedMps, double angleDeg) =>
        Math.Max(1.0, JavelinRangeFactor * Ballistics.Range(launchSpeedMps, angleDeg) * JavelinAngleEfficiency(angleDeg));

    /// <summary>Seconds the dial needs to climb from <see cref="JavelinAngleStart"/> to <paramref name="angleDeg"/>.</summary>
    public static double JavelinHoldFor(double angleDeg) =>
        (Math.Clamp(angleDeg, JavelinAngleStart, JavelinAngleMax) - JavelinAngleStart) / JavelinAngleRate;

    // --- Hammer -----------------------------------------------------------------------------
    public const int HammerMaxSpins = 10;
    public const double HammerReleaseArc = 45;         // degrees either side of straight ahead: the ball glows red here (full distance)
    public const double HammerFoulArc = 90;            // beyond this (ball behind the thrower) the release is a foul

    /// <summary>
    /// Spin speed in revolutions per second after the given (fractional) number of turns. It grows continuously
    /// rather than stepping at every revolution: a short wind-up over the first half turn, then 0.6 plus 0.15 per
    /// turn (1.5 after six turns, 2.1 at the dizzy limit).
    /// </summary>
    public static double HammerSpinSpeed(double revolutions)
    {
        double r = Math.Max(0, revolutions);
        return 0.6 + 0.15 * r - 0.3 * Math.Max(0, 1 - 2 * r);
    }

    /// <summary>
    /// Distance of a release straight down the sector after the given (fractional) number of turns. There is no
    /// launch angle to set: every turn adds 8.5 m, so five turns reach the round-1 standard and seven the round-4 one.
    /// </summary>
    public static double HammerDistance(double revolutions, double luck) =>
        Math.Max(5.0, (30 + 8.5 * Math.Max(0, revolutions)) * luck);

    /// <summary>Penalty for releasing off-centre: 1 straight ahead, about 0.65 at the edge of the front half.</summary>
    public static double HammerDirectionFactor(double headingOffCentreDeg)
    {
        double h = Math.Min(HammerFoulArc, Math.Abs(headingOffCentreDeg)) / HammerFoulArc;
        return 1 - 0.35 * h * h;
    }

    // --- High jump --------------------------------------------------------------------------
    // One RUN press and the jumper runs up on his own at a fixed speed (Track & Field, 1983); he takes
    // off inside a zone painted on the apron, holds the button to set the angle and clears a bar that
    // rises after every valid jump. The bar plane is x = 0.
    public const double HighJumpApproachStart = -18.0;  // metres before the bar where the run-up starts
    public const double HighJumpRunSpeed = 1000;        // cm/s of the automatic run-up: at the best angle on the line it clears up to 2.53, so round 4's last bar (2.48) keeps a few frames of margin
    public const double HighJumpZoneFar = -1.9;         // take-off zone painted on the apron: from here...
    public const double HighJumpZoneNear = -0.4;        // ...to here (a late take-off past it still counts, with less lift)
    public const double HighJumpCrashX = -0.15;         // still on the ground here: he runs into the uprights
    public const double HighJumpZoneBest = -1.15;       // the white line in the middle: full lift
    public const double HighJumpZonePenalty = 0.06;     // share of the lift lost at the edges of the zone
    public const double HighJumpEarlyFalloff = 0.5;     // extra share lost per (0.5 m)^2 of take-off before the zone
    public const double HighJumpAngleStart = 30;        // the meter starts here: nobody takes off flat
    public const double HighJumpAngleRate = 110;        // degrees per second while holding, like the long jump
    public const double HighJumpBestAngle = 68;         // centre of the lift curve (with the sine the optimum is ~75)
    public const double HighJumpAngleTolerance = 55;    // degrees from the best angle at which the lift would be gone
    public const double HighJumpHipHeight = 1.1;        // body centre above the ground when leaving it
    public const double HighJumpBodySag = 0.25;         // how far the draped limbs hang under the body centre over the bar
    public const double HighJumpBarStep = 0.04;         // the bar rises this much after every valid jump
    public const double HighJumpMinFlight = 0.55;       // seconds: even a hopeless hop takes this long to watch

    /// <summary>Take-off speed (m/s) a run-up at <paramref name="runSpeedMps"/> converts into: 8 m/s -> 5.8, 10 m/s -> 6.1.</summary>
    public static double HighJumpTakeoffSpeed(double runSpeedMps) => 4.6 + 0.145 * runSpeedMps;

    /// <summary>Share of the take-off speed that becomes lift at this angle: 1 at the best angle, 0.84 at 90 degrees.</summary>
    public static double HighJumpEfficiency(double angleDeg)
    {
        double d = (angleDeg - HighJumpBestAngle) / HighJumpAngleTolerance;
        return Math.Max(0.1, 1 - d * d);
    }

    /// <summary>Lift kept for a take-off at <paramref name="takeoffX"/>: 1 on the line, 0.94 at the edges of the zone, falling fast before it.</summary>
    public static double HighJumpTakeoffFactor(double takeoffX)
    {
        double half = (HighJumpZoneNear - HighJumpZoneFar) / 2;
        double d = (Math.Max(takeoffX, HighJumpZoneFar) - HighJumpZoneBest) / half;
        double f = 1 - HighJumpZonePenalty * d * d;
        if (takeoffX < HighJumpZoneFar)
        {
            double early = (HighJumpZoneFar - takeoffX) / 0.5;
            f -= HighJumpEarlyFalloff * early * early;
        }
        return Math.Clamp(f, 0.05, 1);
    }

    /// <summary>Vertical take-off speed in m/s before the take-off position is accounted for.</summary>
    public static double HighJumpVerticalSpeed(double runSpeedMps, double angleDeg) =>
        HighJumpTakeoffSpeed(runSpeedMps) * HighJumpEfficiency(angleDeg) * Math.Sin(angleDeg * Math.PI / 180.0);

    /// <summary>How far the body centre rises above <see cref="HighJumpHipHeight"/>, in metres.</summary>
    public static double HighJumpRise(double runSpeedMps, double angleDeg, double takeoffX)
    {
        double vy = HighJumpVerticalSpeed(runSpeedMps, angleDeg);
        return vy * vy / (2 * Ballistics.G) * HighJumpTakeoffFactor(takeoffX);
    }

    /// <summary>Highest point of the body centre for this jump.</summary>
    public static double HighJumpPeak(double runSpeedMps, double angleDeg, double takeoffX) =>
        HighJumpHipHeight + HighJumpRise(runSpeedMps, angleDeg, takeoffX);

    /// <summary>The bar stays up when the body centre passes it with <see cref="HighJumpBodySag"/> to spare.</summary>
    public static bool HighJumpClears(double bodyCentreAtBar, double barHeight) => bodyCentreAtBar - HighJumpBodySag >= barHeight - 1e-9;

    // ======================================================================================
    // Hyper Sports
    // ======================================================================================

    // --- 100 m swim -----------------------------------------------------------------------
    // The arcade swim is about twice as fast as real life, so strokes behave like a slow sprint.
    public const double SwimDistance = 100.0;
    public const double SwimMaxSpeed = 440;            // cm/s cap (11 taps/s swim ~24.6 s, a frantic 16 taps/s ~23.5 s)
    public const double SwimImpulseScale = 0.4;        // each stroke adds 40 cm/s instead of the runner's 100
    public const double SwimCpuAcceleration = 300;     // cm/s^2 for the computer swimmer
    public const double SwimBreathMinInterval = 2.4;   // seconds between BREATHE prompts
    public const double SwimBreathMaxInterval = 3.4;
    public const double SwimFirstBreath = 2.6;         // seconds after the gun until the first prompt
    public const double SwimBreathWindow = 0.9;        // seconds the prompt stays up
    public const double SwimBreathBoost = 30;          // cm/s for a well-timed breath
    public const double SwimChokeFactor = 0.45;        // speed kept when a breath is missed
    public const double SwimChokeLock = 0.5;           // seconds without strokes after choking
    public const double SwimWastedBreathFactor = 0.85; // speed kept when breathing with no prompt
    public const int SwimTieBonus = 3000;              // a dead heat with the other lane (the arcade's 3000-point surprise)

    // --- Skeet shooting ---------------------------------------------------------------------
    // The field is drawn with a fixed camera: x in metres from the left edge, y in metres above the ground.
    public const int SkeetTargets = 20;
    public const int SkeetDoublesFrom = 11;            // from this target on, both houses release together
    public const int SkeetGoldenEvery = 7;             // every seventh target is golden (bonus when hit)
    public const double SkeetFieldWidth = 11.6;        // 256 px / 22 px per metre
    public const double SkeetLeftHouse = 0.6;
    public const double SkeetRightHouse = 11.0;
    public const double SkeetLeftSight = 3.7;          // the two fixed sights (gun positions)
    public const double SkeetRightSight = 7.9;
    public const double SkeetSightHeight = 2.6;
    public const double SkeetLaunchHeight = 1.0;
    public const double SkeetTargetSpeedX = 5.0;       // m/s, towards the far side
    public const double SkeetTargetSpeedY = 5.6;       // m/s upwards at launch: the apex is at the sight
    public const double SkeetHitRadius = 0.62;         // metres around the sight where a shot connects (with no streak)
    // Hyper Sports: every consecutive hit enlarges the sights and speeds the clays up; a miss resets both.
    public const int SkeetStreakSteps = 8;             // hits in a row after which the sight and the pace stop growing
    public const double SkeetSightGrowth = 0.04;       // metres of radius per consecutive hit (0.62 -> 0.94)
    public const double SkeetSpeedGrowth = 0.05;       // share of pace per consecutive hit (x1 -> x1.4); the bigger sight more than pays for it
    public const int SkeetPerfectBonus = 3000;         // the bonus bird after twenty hits out of twenty
    public const double SkeetBonusBirdSpeed = 1.4;
    public const double SkeetBonusBirdDelay = 0.8;     // seconds after the last clay before the bird leaves

    public static double SkeetSightRadius(int streak) => SkeetHitRadius + SkeetSightGrowth * Math.Clamp(streak, 0, SkeetStreakSteps);

    /// <summary>Pace of a clay released with this streak: it flies the same arc through the sight, only faster.</summary>
    public static double SkeetClaySpeed(int streak) => 1 + SkeetSpeedGrowth * Math.Clamp(streak, 0, SkeetStreakSteps);
    public const double SkeetFirstLaunch = 1.2;        // seconds before the first target
    public const double SkeetLaunchIntervalStart = 1.7;
    public const double SkeetLaunchIntervalEnd = 1.05;
    public const double SkeetReload = 0.3;             // seconds between shots of the same gun
    public const int SkeetStreakBonusEvery = 5;        // consecutive hits that pay a bonus
    public const int SkeetStreakBonus = 500;

    // --- Long horse (vault) -----------------------------------------------------------------
    // One RUN press and the vaulter runs by himself at a fixed speed (Hyper Sports, 1984); the skill is
    // in the timing of the board, the push, the twists and the landing.
    public const double VaultBoard = 25.0;             // metres from the start to the springboard
    public const double VaultRunSpeed = 900;           // cm/s of the automatic run-up (the board zone passes in about 0.14 s)
    public const double VaultBoardZone = 1.1;          // metres before the board where a take-off is accepted
    public const double VaultBoardSweetSpot = 0.25;    // best take-off: this far before the board
    public const double VaultHorseStart = 26.2;        // the horse spans 1.6 m past the board
    public const double VaultHorseLength = 1.6;
    public const double VaultHorseHeight = 1.35;
    public const double VaultPreFlight = 0.5;          // seconds from the board to the hands on the horse
    public const double VaultPushEarliest = 0.12;      // seconds on the horse: push window
    public const double VaultPushLatest = 0.5;
    public const double VaultPushBest = 0.3;
    public const double VaultPushAuto = 0.7;           // no press by then: a weak automatic push
    public const double VaultMinFlight = 1.0;          // seconds; a strong push adds up to 0.5
    public const double VaultMinHeight = 1.4;          // metres above the horse; a strong push adds up to 1.2
    public const int VaultMaxTwists = 4;
    public const double VaultStickWindow = 0.22;       // seconds before landing where a press "sticks" it
    public const double VaultBaseScore = 5.0;
    public const double VaultBoardWeight = 1.5;
    public const double VaultPushWeight = 1.5;
    public const double VaultTwistScore = 0.5;
    public const double VaultStickScore = 0.3;
    public const double VaultHalfTwistPenalty = 1.0;

    /// <summary>
    /// Judges' score out of 10: 5.0 base, up to 1.5 for the board, 1.5 for the push, 0.5 per whole twist (up to four) and
    /// 0.3 for sticking the landing; a half twist left over costs 1.0.
    /// </summary>
    public static double VaultScore(double board, double push, double twists, bool stuck)
    {
        double whole = Math.Floor(twists + 1e-9);
        bool half = twists - whole > 1e-9;
        double s = VaultBaseScore + VaultBoardWeight * Math.Clamp(board, 0, 1) + VaultPushWeight * Math.Clamp(push, 0, 1)
            + VaultTwistScore * Math.Min(VaultMaxTwists, whole) + (stuck ? VaultStickScore : 0) - (half ? VaultHalfTwistPenalty : 0);
        return Math.Clamp(s, 0, 10.0);
    }

    // --- Archery ----------------------------------------------------------------------------
    // World units are compressed: the target stands 10 units from the archer (drawn as 30 m).
    public const int ArcheryArrows = 6;
    public const double ArcheryTargetX = 10.0;
    public const double ArcheryTargetCentre = 1.6;     // the target bobs around this height
    public const double ArcheryTargetSwing = 1.0;      // metres above and below the centre
    public const double ArcheryTargetSpeed = 1.3;      // radians per second for the first arrow
    public const double ArcheryTargetSpeedStep = 0.12; // faster for each later arrow
    public const double ArcheryTargetRadius = 1.1;     // outer edge of the face: ten rings of ArcheryRing
    public const double ArcheryRing = 0.11;            // width of each of the ten rings (10 = centre)
    public const double ArcheryBowHeight = 1.3;        // release height
    public const double ArrowSpeed = 14.0;             // units per second
    // The elevation on screen is the arcade's: it climbs from 0.0 while the button is held and about 5.0 puts the
    // arrow on the middle of the target's travel. The bow itself is tilted ArcheryLaunchAngle(elevation) degrees.
    public const double ArcheryAngleRate = 20;         // degrees of elevation per second while holding (1/3 a frame): 5.0 comes after a quarter of a second
    public const double ArcheryMaxAngle = 10;          // the arrow leaves by itself up here (over the target)
    public const double ArcheryIdealAngle = 5.0;       // elevation that hits the centre of the target at mid height with no wind
    public const double ArcheryLaunchBase = 6;         // degrees of the bow at elevation 0: the arrow falls short
    public const double ArcheryLaunchPerDegree = 2.2;  // degrees of the bow per degree of elevation
    public const int ArcheryMaxWind = 7;               // the wind is shown as 0-7 with its direction

    /// <summary>Real launch angle of the arrow for the elevation shown on screen.</summary>
    public static double ArcheryLaunchAngle(double elevation) => ArcheryLaunchBase + ArcheryLaunchPerDegree * elevation;
    public const double ArcheryWindLift = 0.5;         // metres of lift (or drop) at the target per unit of wind
    public const double ArcheryTimeout = 8.0;          // seconds before an arrow is shot by itself
    public const int ArcheryBullseyeStreak = 3;        // three tens in a row pay a bonus

    /// <summary>Points for an arrow that lands <paramref name="offset"/> metres from the centre (0 = miss).</summary>
    public static int ArcheryPoints(double offset)
    {
        double d = Math.Abs(offset);
        if (d > ArcheryTargetRadius) return 0;
        return Math.Max(1, 10 - (int)Math.Floor(d / ArcheryRing + 1e-9));
    }

    // --- Triple jump ------------------------------------------------------------------------
    public const double TripleJumpBoard = 35.0;
    public const double TripleJumpPitStart = 9.0;      // metres past the board where the sand begins
    public const double TripleJumpOvershoot = 0.6;
    public const double TripleJumpContactWindow = 0.35;// seconds on the ground to press for the next phase
    public const double TripleJumpSpeedKept = 0.9;     // speed kept at each landing
    public const double TripleJumpLateSpeedKept = 0.7; // speed kept when the press comes too late
    public const double TripleJumpLateAngle = 10;

    // As in the arcade the three phases want rising angles: the hop is at its longest near 35 degrees, the
    // step near 41 and the jump at 45. Hitting the three (within a degree) also calls the hidden visitor.
    public const double TripleJumpHopAngle = 35;
    public const double TripleJumpStepAngle = 41;
    public const double TripleJumpJumpAngle = 45;
    public const double TripleJumpSecretTolerance = 1.0;
    public const int TripleJumpSecretPoints = 3000;

    /// <summary>Best take-off angle of a phase (0 = hop, 1 = step, 2 = jump).</summary>
    public static double TripleJumpBestAngle(int phase) => phase switch
    {
        0 => TripleJumpHopAngle,
        1 => TripleJumpStepAngle,
        _ => TripleJumpJumpAngle,
    };

    /// <summary>
    /// Share of the phase's full range kept at an angle: 1 at the phase's best angle, falling like a sine on
    /// both sides down to 0 at 0 and 90 degrees (for a best angle of 45 this is exactly sin 2a).
    /// </summary>
    public static double TripleJumpAngleFactor(int phase, double angleDeg)
    {
        double best = TripleJumpBestAngle(phase);
        double a = Math.Clamp(angleDeg, 0, 90);
        double quarter = a <= best ? a / best : 1 + (a - best) / (90 - best);
        return Math.Sin(quarter * Math.PI / 2);
    }

    /// <summary>Length of one phase (0 = hop, 1 = step, 2 = jump) for a take-off speed and angle.</summary>
    public static double TripleJumpPhaseDistance(int phase, double speedMps, double angleDeg)
    {
        double r = speedMps * speedMps / Ballistics.G * TripleJumpAngleFactor(phase, angleDeg);
        return phase switch
        {
            // 11 m/s at the best angles: hop 6.7 m, step 5.0 m (speed x0.9), jump 5.8 m (x0.81) -> 17.4 m. The fixed part
            // of each phase is sized so the arcade standards (12.00, 14.50, 15.50) ask for about 8, 9.5 and 10 taps/s.
            0 => Math.Max(0.4, 0.40 * r + 1.8),
            1 => Math.Max(0.4, 0.35 * r + 1.5),
            _ => Math.Max(0.4, 0.50 * r + 1.8),
        };
    }

    // --- Weightlifting ----------------------------------------------------------------------
    public const double WeightStep = 5;                // kilograms added after a good lift
    public const double CleanTimeLimit = 5.0;          // seconds to bring the bar to the chest
    public const double CleanImpulseAlternate = 0.09;  // power per alternating press
    public const double CleanImpulseRepeat = 0.03;
    public const double CleanDecay = 0.25;             // power lost per second
    public const double JerkDelay = 0.15;              // seconds after the clean before the PRESS prompt
    public const double JerkWindow = 0.7;              // seconds to press once prompted
    // The jerk follows the arcade: no balancing, just hammering. JUMP/THROW on the flash gives the bar a first
    // shove (JerkDriveStart); every RUN press adds the clean's impulse and the weight pulls the drive down all
    // the time. At JerkDriveTop the arms lock; while the drive stays above JerkOverheadFraction of it the
    // judges' lights come on one by one, a third of HoldSeconds apart. Drive at zero = the bar falls.
    // Taps per second just to keep the bar from sinking: 150 kg 5, 165 kg 6.1, 180 kg 7.2, 190 kg 8,
    // 200 kg 8.7, 220 kg 10.2, 250 kg 12.4.
    public const double HoldSeconds = 1.8;             // seconds overhead until the third light
    public const double JerkDriveStart = 0.2;
    public const double JerkDriveTop = 0.6;
    public const double JerkOverheadFraction = 0.8;
    public const double JerkTimeLimit = 8.0;           // seconds from the jerk to the third light before the arms give in
    public const double WeightMax = 300;               // heaviest bar the lifter can ask for
    public const double LiftedHoldSeconds = 0.8;       // the good lift is shown before the bar is let go
    public const double BarFallSeconds = 0.35;         // overhead to the floor
    public const double BarBonusWindow = 0.15;         // seconds around the bar hitting the floor for the both-RUN bonus
    public const double BarBonusQuietAfter = 0.3;      // RUN presses later than this into the celebration (outside the window) spoil the bonus

    /// <summary>Drive lost per second during the jerk: 0.45 at 150 kg, one more per 150 kg above that.</summary>
    public static double JerkDecay(double kg) => 0.45 + Math.Max(0, kg - 150) / 150.0;

    /// <summary>Power needed to clean a bar: 1 at 150 kg, growing with the weight.</summary>
    public static double CleanPowerNeeded(double kg) => 1.0 + Math.Max(0, kg - 150) / 150.0;

    // --- Pole vault ---------------------------------------------------------------------------
    // The bar plane is at x = 0 and the box (the silver trap the pole goes into) just before it.
    public const double PoleVaultApproachStart = -24.0; // metres before the bar where the run-up starts
    public const double PoleVaultRunSpeed = 800;        // cm/s of the automatic run-up
    public const double PoleVaultBoxX = -0.6;           // centre of the box
    public const double PoleVaultBoxHalfWidth = 0.6;    // the tip must come down within this of the centre (about 9 frames of run-up)
    public const double PoleVaultPerfectPlant = 0.07;   // within this of the centre the plant is perfect (one frame of run-up)
    public const double PoleVaultPlantTime = 0.2;       // seconds the tip takes to come down while the button is held
    public const double PoleVaultGripLength = 4.6;      // metres from the tip to the vaulter's top hand
    public const double PoleVaultPoleLength = 5.0;
    public const double PoleVaultCarryHandHeight = 1.2; // hands on the pole while running...
    public const double PoleVaultPlantHandHeight = 2.1; // ...and stretched overhead at the plant
    public const double PoleVaultCarryTipHeight = 2.6;  // the tip rides this high during the run-up
    public const double PoleVaultCrashX = PoleVaultBoxX - 1.6; // still running here without a plant: foul
    public const double PoleVaultTopTime = 0.85;        // seconds from the plant until the pole stands upright (90 degrees)
    public const double PoleVaultHoldLimit = 0.30;      // held this long past the top he comes back down with the pole
    public const double PoleVaultMaxHeight = 6.12;      // bar cleared by a perfect plant and a perfect release, before the taps
    public const double PoleVaultPlantLoss = 0.30;      // metres lost with the tip at the edge of the box (quadratic)
    public const double PoleVaultReleaseLoss = 43.2;    // metres lost per second^2 away from the top: 1.2 cm x frames^2
    public const double PoleVaultTapBoost = 0.02;       // each RUN tap while still rising after letting go...
    public const double PoleVaultTapCap = 0.10;         // ...up to this much
    public const double PoleVaultRiseTime = 0.5;        // seconds from letting go to the top of the flight (over the bar)
    public const double PoleVaultBarStep = 0.05;        // the bar rises this much after every clearance
    public const double PoleVaultHipHeight = 1.1;       // body centre above the feet
    public const double PoleVaultBodyClearance = 0.25;  // body centre over the bar at the top of a just-good-enough vault
    public const double PoleVaultMatStart = 0.5;        // the landing mat: from here...
    public const double PoleVaultMatEnd = 5.6;          // ...to here
    public const double PoleVaultMatHeight = 0.9;
    public const double PoleVaultLandingX = 2.6;        // where he comes down on the mat
    public const int PoleVaultMoleBonusCap = 8000;      // 1000, 2000, 4000, 8000 for consecutive perfect vaults

    /// <summary>Horizontal distance from the vaulter to the tip when it meets the ground with his arms overhead.</summary>
    public static double PoleVaultReach => Math.Sqrt(PoleVaultGripLength * PoleVaultGripLength - PoleVaultPlantHandHeight * PoleVaultPlantHandHeight);

    /// <summary>Angle of the pole with the ground at the plant, in degrees; it reaches 90 at <see cref="PoleVaultTopTime"/>.</summary>
    public static double PoleVaultPlantAngle => Math.Asin(PoleVaultPlantHandHeight / PoleVaultGripLength) * 180.0 / Math.PI;

    /// <summary>
    /// Highest bar a vault clears before the taps: full height for a tip in the centre of the box let go
    /// exactly at the top, less the further the plant (metres) and the release (seconds) were off.
    /// </summary>
    public static double PoleVaultHeight(double plantError, double releaseError)
    {
        double p = plantError / PoleVaultBoxHalfWidth;
        return Math.Max(0, PoleVaultMaxHeight - PoleVaultPlantLoss * p * p - PoleVaultReleaseLoss * releaseError * releaseError);
    }
}
