using PrankAndField.Core;
using PrankAndField.Core.Events;
using PrankAndField.Engine.Graphics;
using PrankAndField.Engine.Sprites;

namespace PrankAndField.Engine.Rendering;

/// <summary>Draws the playfield of each event: scenery, athletes, implements, critters, particles and in-field readouts.</summary>
public static class EventRenderers
{
    public static void Draw(DrawList dl, Game game, EventSimulation sim, double time, Fx fx)
    {
        switch (sim)
        {
            case SwimmingSimulation sw: DrawSwimming(dl, game, sw, time); break;
            case HurdlesSimulation h: DrawRace(dl, game, h, time, fx); break;
            case RaceSimulation r: DrawRace(dl, game, r, time, fx); break;
            case LongJumpSimulation lj: DrawLongJump(dl, game, lj, time, fx); break;
            case JavelinSimulation jv: DrawJavelin(dl, game, jv, time, fx); break;
            case HammerSimulation hm: DrawHammer(dl, game, hm, time, fx); break;
            case HighJumpSimulation hj: DrawHighJump(dl, game, hj, time, fx); break;
            case SkeetSimulation sk: DrawSkeet(dl, game, sk, time); break;
            case VaultSimulation v: DrawVault(dl, game, v, time); break;
            case ArcherySimulation ar: DrawArchery(dl, game, ar, time); break;
            case TripleJumpSimulation tj: DrawTripleJump(dl, game, tj, time); break;
            case WeightliftingSimulation wl: DrawWeightlifting(dl, game, wl, time); break;
            case PoleVaultSimulation pv: DrawPoleVault(dl, game, pv, time); break;
        }
        fx.DrawScreen(dl);
    }

    // ------------------------------------------------------------------ races

    private static void DrawRace(DrawList dl, Game game, RaceSimulation race, double time, Fx fx)
    {
        var loc = game.Localizer;
        // lane 2 on top (player 2 / computer), lane 1 below, each scrolling on its own.
        var byIndex = race.Athletes.OrderByDescending(a => a.PlayerIndex).ToList();
        double scrollForStands = 0;
        for (int i = 0; i < byIndex.Count; i++)
        {
            var a = byIndex[i];
            double top = i == 0 ? Layout.StripATop : Layout.StripBTop;
            if (byIndex.Count == 1) top = Layout.StripBTop;
            double camera = Layout.CameraFor(a.X);
            if (a.PlayerIndex == 0) scrollForStands = camera * Layout.PxPerMeterX;
            string label = a.IsCpu ? loc["hud.computer"] : loc.Format("hud.player", a.PlayerIndex + 1) + " " + a.Name;
            Stadium.DrawLaneStrip(dl, top, camera, a.PlayerIndex + 1, race.Distance, label, a.IsCpu ? Palette.HudBlue : Palette.HudBlue);
            double ground = Layout.StripGround(top);
            dl.PushClip(0, top, Screen.Width, Layout.StripHeight);
            if (race is HurdlesSimulation hs)
            {
                foreach (var h in hs.HurdlesFor(a.PlayerIndex))
                {
                    double sx = Layout.ToScreenX(h.X, camera);
                    if (sx < -10 || sx > Screen.Width + 10) continue;
                    Stadium.DrawHurdle(dl, sx, ground, h.FallAnim);
                }
            }
            double ax = Layout.ToScreenX(a.X, camera);
            double heightPx = a.Y * Layout.PxPerMeterY;
            AthleteSprite.Draw(dl, ax, ground - heightPx, a, time);
            fx.Draw(dl, a.PlayerIndex, camera, ground);
            foreach (var c in race.Critters) Stadium.DrawCritter(dl, c, Layout.ToScreenX(c.X, camera), ground);
            dl.PopClip();
        }
        if (byIndex.Count == 1) Stadium.DrawGrass(dl, Layout.StripATop, Layout.StripHeight, 0);
        Hud.DrawRaceBand(dl, game, race);
        Stadium.DrawStands(dl, scrollForStands, time);
        Stadium.DrawWall(dl, loc, loc[race.Kind.Key()], game.Round, scrollForStands, time);

        // bottom bar: the human speed; with two human runners (local two-player or online) each gets a bar.
        var humans = race.Athletes.Where(a => !a.IsCpu).OrderBy(a => a.PlayerIndex).ToList();
        if (humans.Count >= 2) Hud.DrawSpeedBars(dl, game, humans);
        else Hud.DrawSpeedBar(dl, game, (humans.Count == 1 ? humans[0] : race.Athletes[0]).Runner.SpeedCm);

        // start-sequence banners
        string banner = race.Phase switch
        {
            RacePhase.OnYourMarks => loc["banner.on_your_marks"],
            RacePhase.GetSet => loc["banner.get_set"],
            RacePhase.Running when race.RaceTime < 0.8 => loc["banner.go"],
            _ => string.Empty,
        };
        if (race.Banner != BannerKind.None) banner = Hud.BannerText(race, loc);
        if (banner.Length > 0) Hud.DrawBanner(dl, banner, race.Banner == BannerKind.FalseStart ? Palette.HudRed : Palette.HudYellow, Layout.FieldTop + 44, 1.3);

        // finishing times above the lanes
        foreach (var a in race.Athletes.Where(x => x.Finished && race.Phase >= RacePhase.Results))
        {
            double top = race.Athletes.Count == 1 || a == byIndex[^1] ? Layout.StripBTop : Layout.StripATop;
            if (a.Disqualified) Hud.ShadowText(dl, Screen.Width / 2, top + 2, loc["banner.foul"], Palette.HudRed, 1, TextAlign.Center);
            else
            {
                dl.FillRect(Screen.Width / 2 - 20, top + 0.5, 40, 10, Palette.Black);
                Hud.DrawTimer(dl, Screen.Width / 2, top + 2, a.FinishTime, a.IsCpu ? Palette.White : Palette.HudYellow, 1, TextAlign.Center);
            }
        }
    }

    // ------------------------------------------------------------------ long jump

    private static void DrawLongJump(DrawList dl, Game game, LongJumpSimulation lj, double time, Fx fx)
    {
        var loc = game.Localizer;
        var a = lj.CurrentAthlete;
        double camera = Layout.CameraFor(a.X, 0, lj.BoardX + 11 - Screen.Width / Layout.PxPerMeterX + 1);
        double ground = Layout.FieldTop + 58;
        double mark = lj.State == JumpState.Landed && lj.AttemptsFor(a.PlayerIndex)[lj.CurrentTry - 1].Mark is double m ? m : 0;
        Stadium.DrawLongJumpField(dl, camera, lj.BoardX, mark);
        dl.PushClip(0, Layout.FieldTop, Screen.Width, Layout.FieldBottom - Layout.FieldTop);
        foreach (var c in lj.Critters) Stadium.DrawCritter(dl, c, Layout.ToScreenX(c.X, camera), ground);
        double ax = Layout.ToScreenX(a.X, camera);
        double heightPx = a.Y * Layout.PxPerMeterY;
        AthleteSprite.Draw(dl, ax, ground - heightPx, a, time);
        fx.Draw(dl, 0, camera, ground);
        dl.PopClip();
        Stadium.DrawStands(dl, camera * Layout.PxPerMeterX, time);
        Stadium.DrawWall(dl, loc, loc[lj.Kind.Key()], game.Round, camera * Layout.PxPerMeterX, time);
        Hud.DrawSpeedBar(dl, game, a.Runner.SpeedCm);
        if (lj.ShowAngle) Hud.DrawAngleBox(dl, Math.Clamp(ax, 20, Screen.Width - 20), Layout.FieldBottom - 15, lj.Angle);
        DrawFieldBanner(dl, game, lj);
    }

    // ------------------------------------------------------------------ javelin

    private static void DrawJavelin(DrawList dl, Game game, JavelinSimulation jv, double time, Fx fx)
    {
        var loc = game.Localizer;
        var a = jv.CurrentAthlete;
        double follow = jv.State is ThrowState.Flight or ThrowState.Landed ? jv.JavelinX : a.X;
        double camera = Layout.CameraFor(follow);
        double ground = Layout.FieldTop + 60;
        Stadium.DrawJavelinField(dl, camera, jv.LineX);
        dl.PushClip(0, Layout.FieldTop, Screen.Width, Layout.FieldBottom - Layout.FieldTop);
        foreach (var c in jv.Critters) Stadium.DrawCritter(dl, c, Layout.ToScreenX(c.X, camera), ground);
        double ax = Layout.ToScreenX(a.X, camera);
        AthleteSprite.Draw(dl, ax, ground, a, time);
        // the javelin: in hand before release, flying after.
        if (jv.State is ThrowState.Approach or ThrowState.WindUp)
        {
            var pose = AthleteSprite.PoseFor(a.Pose, a.AnimPhase, time);
            var hand = AthleteSprite.NearHand(pose);
            double hx = ax + hand.X, hy = ground - hand.Y;
            double ang = jv.State == ThrowState.WindUp ? -jv.Angle : -10;
            DrawJavelin(dl, hx, hy, ang, 16);
        }
        else if (jv.JavelinVisible)
        {
            // Flight heights are squashed so a normal throw stays on screen; only bird-high throws leave the top.
            double jx = Layout.ToScreenX(jv.JavelinX, camera);
            double jy = ground - jv.JavelinY * Layout.PxPerMeterY * Layout.FlightSquash;
            DrawJavelin(dl, jx, jy, -jv.JavelinAngle, 16);
        }
        fx.Draw(dl, 0, camera, ground);
        dl.PopClip();
        Stadium.DrawStands(dl, camera * Layout.PxPerMeterX, time);
        Stadium.DrawWall(dl, loc, loc[jv.Kind.Key()], game.Round, camera * Layout.PxPerMeterX, time);
        Hud.DrawSpeedBar(dl, game, a.Runner.SpeedCm);
        if (jv.ShowAngle && jv.State == ThrowState.WindUp) Hud.DrawAngleBox(dl, Math.Clamp(ax, 20, Screen.Width - 20), Layout.FieldBottom - 15, jv.Angle);
        if (jv.State == ThrowState.Flight)
        {
            Hud.ShadowText(dl, Screen.Width - 6, Layout.FieldTop + 4, Stadium.FormatMeters(jv.Distance), Palette.White, 1, TextAlign.Right);
        }
        DrawFieldBanner(dl, game, jv);
    }

    private static void DrawJavelin(DrawList dl, double cx, double cy, double angleDeg, double length)
    {
        var dir = Vec2.FromAngle(angleDeg);
        var tail = new Vec2(cx, cy) - dir * (length * 0.45);
        var tip = new Vec2(cx, cy) + dir * (length * 0.55);
        dl.Line(tail, tip, 1.1, Palette.Javelin);
        dl.Line(tip - dir * 3, tip, 1.6, Palette.JavelinTip);
        var grip = new Vec2(cx, cy);
        dl.Line(grip - dir * 1.5, grip + dir * 1.5, 1.8, Palette.HudRed);
    }

    // ------------------------------------------------------------------ hammer

    private static void DrawHammer(DrawList dl, Game game, HammerSimulation hm, double time, Fx fx)
    {
        var loc = game.Localizer;
        var a = hm.CurrentAthlete;
        double follow = hm.State is HammerState.Flight or HammerState.Landed ? hm.HammerX : 0;
        double camera = Layout.CameraFor(follow, -2.0);
        double ground = Layout.FieldTop + 60;
        Stadium.DrawHammerField(dl, camera);
        dl.PushClip(0, Layout.FieldTop, Screen.Width, Layout.FieldBottom - Layout.FieldTop);
        double ax = Layout.ToScreenX(0, camera);
        double fxGround = ground;

        if (hm.State is HammerState.Ready or HammerState.Spinning or HammerState.Aiming or HammerState.Fouled)
        {
            // The release gate: the ball glows red while it passes over this arc, the mouth of the sector.
            if (hm.State != HammerState.Fouled) DrawReleaseGate(dl, ax, ground, time);

            // The ball rests on the ground before the spin, rises to hand height over the first half turn and
            // drops where it was when the attempt is fouled.
            double lift = hm.State is HammerState.Spinning or HammerState.Aiming ? Math.Clamp((hm.HammerHeading - HammerSimulation.StartHeading) / 180.0, 0, 1) : 0;
            double ballHeight = 1 + (SpinnerSprite.OrbitHeight(hm.HammerHeading) - 1) * lift;
            var ball = SpinnerSprite.BallAt(ax, ground, hm.HammerHeading, ballHeight);
            bool behind = Math.Sin(hm.HammerHeading * Math.PI / 180.0) < 0;
            var ballColor = hm.State is HammerState.Spinning or HammerState.Aiming && hm.InReleaseArc ? Palette.HammerHot : Palette.Hammer;

            if (hm.State == HammerState.Fouled)
            {
                // the athlete has fallen or is reeling; the hammer lies on the ground where it was
                DrawHammerBall(dl, ax + 4, ground - 6, ball.X, ball.Y, ballColor);
                AthleteSprite.Draw(dl, ax, ground, AthleteSprite.PoseFor(a.Pose, a.AnimPhase, time), AthleteColors.For(a), 1, 0, a.PlayerIndex + 1);
            }
            else
            {
                var colors = AthleteColors.For(a);
                var hands = SpinnerSprite.HandsAt(ax, ground, hm.HammerHeading);
                // behind the thrower the wire and the ball pass behind the body
                if (behind) DrawHammerBall(dl, hands.X, hands.Y, ball.X, ball.Y, ballColor);
                SpinnerSprite.Draw(dl, ax, ground, hm.HammerHeading, colors, a.PlayerIndex + 1);
                if (!behind) DrawHammerBall(dl, hands.X, hands.Y, ball.X, ball.Y, ballColor);
            }
        }
        else
        {
            AthleteSprite.Draw(dl, ax, ground, a, time);
            // The hammer leaves in the direction the press caught it: it drifts across the sector as it flies
            // (its flat shadow shows where), and past either line it lands out.
            double hx = Layout.ToScreenX(hm.HammerX, camera);
            double side = Math.Clamp(hm.ThrowHeading / Rules.HammerSectorArc, -1.7, 1.7);
            double gy = ground + HammerDrift(side, hx - ax);
            fxGround = hm.State == HammerState.Landed ? gy : ground;
            double hy = gy - hm.HammerY * Layout.PxPerMeterY * Layout.FlightSquash;
            if (hm.HammerY > 0) dl.FillEllipse(hx, gy, 2.6, 1, Palette.Grass.Darker(0.7));
            // the wire trails behind the ball, swinging round as it tumbles
            var wire = Vec2.FromAngle(200 + 40 * Math.Sin(hm.HammerX * 0.9)) * 5;
            dl.Line(hx, hy, hx + wire.X, hy + wire.Y, 0.8, Palette.Wire);
            dl.FillCircle(hx, hy, 2.6, Palette.Hammer);
        }
        fx.Draw(dl, 0, camera, fxGround);
        foreach (var c in hm.Critters) Stadium.DrawCritter(dl, c, Layout.ToScreenX(c.X, camera), ground);
        dl.PopClip();
        Stadium.DrawStands(dl, camera * Layout.PxPerMeterX, time);
        Stadium.DrawWall(dl, loc, loc[hm.Kind.Key()], game.Round, camera * Layout.PxPerMeterX, time);
        Hud.DrawSpeedBar(dl, game, hm.SpeedReadout(a.PlayerIndex), $"{loc["hud.spins"]} {hm.SpinsCompleted}");
        if (hm.ShowAngle && hm.State is HammerState.Aiming or HammerState.Flight)
            Hud.DrawAngleBox(dl, ax, Layout.FieldBottom - 15, hm.State == HammerState.Aiming ? hm.Angle : hm.ReleaseAngle);
        if (hm.State == HammerState.Flight && !hm.OutOfSector)
            Hud.ShadowText(dl, Screen.Width - 6, Layout.FieldTop + 4, Stadium.FormatMeters(hm.Distance), Palette.White, 1, TextAlign.Right);
        DrawFieldBanner(dl, game, hm);
    }

    /// <summary>Screen slope of the sector lines of <see cref="Stadium.DrawHammerField"/>: pixels across per pixel downfield.</summary>
    private const double HammerSectorSlope = 0.165;

    /// <summary>
    /// Pixels across the field for a hammer <paramref name="downfieldPx"/> from the circle: it follows the sector
    /// lines near the circle and levels off, so a fair throw stays in the middle band of the strip and a foul
    /// one runs along its edge.
    /// </summary>
    private static double HammerDrift(double side, double downfieldPx) =>
        Math.Clamp(side * Math.Min(HammerSectorSlope * Math.Max(0, downfieldPx), 22), -40, 36);

    /// <summary>Red arc on the ground in front of the circle, under the stretch of the orbit that points into the sector; it blinks between two reds.</summary>
    private static void DrawReleaseGate(DrawList dl, double ax, double ground, double time)
    {
        const int segments = 10;
        var pts = new Vec2[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            double deg = -Rules.HammerSectorArc + i * 2 * Rules.HammerSectorArc / segments;
            pts[i] = SpinnerSprite.BallAt(ax, ground, deg, -0.5);
        }
        dl.Polyline(1.2, Math.Sin(time * 6) > 0 ? Palette.HammerHot : Palette.HammerHot.Darker(0.7), pts);
    }

    private static void DrawHammerBall(DrawList dl, double handX, double handY, double hx, double hy, Rgba color)
    {
        dl.Line(handX, handY, hx, hy, 0.8, Palette.Wire);
        dl.FillCircle(hx, hy, 2.8, color);
    }

    // ------------------------------------------------------------------ high jump

    private static void DrawHighJump(DrawList dl, Game game, HighJumpSimulation hj, double time, Fx fx)
    {
        var loc = game.Localizer;
        var a = hj.CurrentAthlete;
        // The camera follows the run-up and parks with the bar at about a third of the screen, mat beside it.
        double camera = Layout.CameraFor(a.X, Rules.HighJumpApproachStart - 1.5, -HighJumpBarScreenX / Layout.PxPerMeterX);
        double ground = Layout.FieldTop + 62;
        Stadium.DrawHighJumpField(dl, camera, hj.BarHeight, hj.BarFallAnim, ground);
        dl.PushClip(0, Layout.FieldTop, Screen.Width, Layout.FieldBottom - Layout.FieldTop);
        foreach (var c in hj.Critters) Stadium.DrawCritter(dl, c, Layout.ToScreenX(c.X, camera), ground);
        double ax = Layout.ToScreenX(a.X, camera);
        // The mat is drawn in false perspective: whoever lands on it stands a few pixels "up" the mat. The lift
        // blends in over the second half of the flight so the landing does not pop.
        double matLift = 0;
        if (hj.OnMat)
        {
            double t = Math.Clamp((hj.FlightProgress - 0.5) / 0.5, 0, 1);
            matLift = Stadium.HighJumpMatLift * t * t * (3 - 2 * t);
        }
        double heightPx = a.Y * Layout.PxPerMeterY;
        double ay = ground - heightPx - matLift;
        if (hj.State == HighJumpState.Airborne)
        {
            // Fosbury flop: after the take-off stretch the jumper turns his back to the bar (mirrored sprite)
            // and rotates head first over it, landing on his shoulders. A few cosmetic pixels of extra lift in
            // the middle of the flight keep the draped limbs clear of the bar line on a narrow clearance.
            ay -= 3 * Math.Sin(Math.PI * hj.FlightProgress);
            var pose = AthleteSprite.PoseFor(a.Pose, a.AnimPhase, time);
            double facing = hj.FlightProgress < 0.1 ? 1 : -1;
            AthleteSprite.Draw(dl, ax, ay, pose, AthleteColors.For(a), facing, a.Rotation, a.PlayerIndex + 1);
        }
        else
        {
            AthleteSprite.Draw(dl, ax, ay, a, time);
        }
        fx.Draw(dl, 0, camera, ground);
        dl.PopClip();
        Stadium.DrawStands(dl, camera * Layout.PxPerMeterX, time);
        Stadium.DrawWall(dl, loc, loc[hj.Kind.Key()], game.Round, camera * Layout.PxPerMeterX, time);
        Hud.DrawSpeedBar(dl, game, a.Runner.SpeedCm, $"{loc["hud.bar"]} {Stadium.FormatMeters(hj.BarHeight)}");
        if (hj.ShowAngle && hj.State == HighJumpState.Airborne) Hud.DrawAngleBox(dl, Math.Clamp(ax, 20, Screen.Width - 20), Layout.FieldBottom - 15, hj.Angle);
        DrawFieldBanner(dl, game, hj);
    }

    /// <summary>Screen x where the high-jump bar parks once the camera stops following the run-up.</summary>
    private const double HighJumpBarScreenX = 118;

    // ================================================================== Hyper Sports

    // ------------------------------------------------------------------ swimming

    private static void DrawSwimming(DrawList dl, Game game, SwimmingSimulation sw, double time)
    {
        var loc = game.Localizer;
        var byIndex = sw.Athletes.OrderByDescending(a => a.PlayerIndex).ToList();
        double scrollForStands = 0;
        for (int i = 0; i < byIndex.Count; i++)
        {
            var a = byIndex[i];
            double top = i == 0 ? Layout.StripATop : Layout.StripBTop;
            if (byIndex.Count == 1) top = Layout.StripBTop;
            double camera = Layout.CameraFor(a.X);
            if (a.PlayerIndex == 0) scrollForStands = camera * Layout.PxPerMeterX;
            string label = a.IsCpu ? loc["hud.computer"] : loc.Format("hud.player", a.PlayerIndex + 1) + " " + a.Name;
            Stadium.DrawPoolStrip(dl, top, camera, a.PlayerIndex + 1, sw.Distance, label, Palette.HudBlue, time);
            double ground = Layout.StripGround(top);
            double waterLine = top + 21;
            dl.PushClip(0, top, Screen.Width, Layout.StripHeight);
            double ax = Layout.ToScreenX(a.X, camera);
            bool swimming = a.Pose is Pose.Swim or Pose.Breathe;
            double ay = swimming ? waterLine : ground;
            // wake behind the swimmer
            if (swimming && a.Runner.SpeedCm > 20)
            {
                for (int k = 0; k < 4; k++)
                {
                    double wx = ax - 10 - k * 6 - (time * 40) % 6;
                    dl.FillRect(wx, waterLine + 1 + Math.Sin(time * 6 + k) * 1.2, 4, 1, Palette.WaterLight);
                }
            }
            AthleteSprite.Draw(dl, ax, ay, a, time);
            if (swimming) dl.FillRect(ax - 14, waterLine + 2.5, 28, 1.2, Palette.Water);
            if (sw.IsChoking(a.PlayerIndex))
            {
                for (int k = 0; k < 3; k++)
                {
                    double by = waterLine - 4 - ((time * 18 + k * 5) % 12);
                    dl.FillCircle(ax + 10 + k * 3, by, 1.1, Palette.WaterLight);
                }
            }
            if (!a.IsCpu && sw.BreathPrompt(a.PlayerIndex))
                Hud.DrawPrompt(dl, ax + 6, top + 1, loc["hud.breathe"], Palette.HudYellow, sw.BreathWindowLeft(a.PlayerIndex));
            dl.PopClip();
        }
        if (byIndex.Count == 1) dl.FillRect(0, Layout.StripATop, Screen.Width, Layout.StripHeight, Palette.Grass);
        Hud.DrawRaceBand(dl, game, sw);
        Stadium.DrawStands(dl, scrollForStands, time);
        Stadium.DrawWall(dl, loc, loc[sw.Kind.Key()], game.Round);

        // bottom bar: the human speed; with two human swimmers (local two-player or online) each gets a bar.
        var humans = sw.Athletes.Where(a => !a.IsCpu).OrderBy(a => a.PlayerIndex).ToList();
        if (humans.Count >= 2) Hud.DrawSpeedBars(dl, game, humans, Rules.SwimMaxSpeed * 1.1);
        else Hud.DrawSpeedBar(dl, game, (humans.Count == 1 ? humans[0] : sw.Athletes[0]).Runner.SpeedCm, null, Rules.SwimMaxSpeed * 1.1);

        string banner = sw.Phase switch
        {
            RacePhase.OnYourMarks => loc["banner.on_your_marks"],
            RacePhase.GetSet => loc["banner.get_set"],
            RacePhase.Running when sw.RaceTime < 0.8 => loc["banner.go"],
            _ => string.Empty,
        };
        if (sw.Banner != BannerKind.None) banner = Hud.BannerText(sw, loc);
        if (banner.Length > 0) Hud.DrawBanner(dl, banner, sw.Banner == BannerKind.FalseStart ? Palette.HudRed : Palette.HudYellow, Layout.FieldTop + 44, 1.3);

        foreach (var a in sw.Athletes.Where(x => x.Finished && sw.Phase >= RacePhase.Results))
        {
            double top = sw.Athletes.Count == 1 || a == byIndex[^1] ? Layout.StripBTop : Layout.StripATop;
            if (a.Disqualified) PixelFont.Draw(dl, Screen.Width / 2, top + 2, loc["banner.foul"], Palette.HudRed, 1, TextAlign.Center);
            else Hud.DrawTimer(dl, Screen.Width / 2, top + 2, a.FinishTime, a.IsCpu ? Palette.White : Palette.HudYellow, 1, TextAlign.Center);
        }
    }

    // ------------------------------------------------------------------ skeet

    private static void DrawSkeet(DrawList dl, Game game, SkeetSimulation sk, double time)
    {
        var loc = game.Localizer;
        var a = sk.CurrentAthlete;
        double ground = Layout.FieldTop + 82;
        Stadium.DrawSkeetRange(dl, ground, sk.TargetInSight(0), sk.TargetInSight(1), sk.SightRadius);
        dl.PushClip(0, Layout.FieldTop, Screen.Width, Layout.FieldBottom - Layout.FieldTop);
        foreach (var t in sk.Targets)
        {
            if (t.Hit || t.Gone) continue;
            if (t.BonusBird) Stadium.DrawBonusBird(dl, t.X * Layout.PxPerMeterX, ground - t.Y * Layout.SkeetPxPerMeterY, t.Side == 0 ? 1 : -1, time);
            else Stadium.DrawClay(dl, t.X * Layout.PxPerMeterX, ground - t.Y * Layout.SkeetPxPerMeterY, t.Golden);
        }
        // the shooter faces the sight of the last gun fired; the gun points at that sight
        double ax = a.X * Layout.PxPerMeterX;
        var colors = AthleteColors.For(a);
        var pose = AthleteSprite.PoseFor(a.Pose, a.AnimPhase, time);
        AthleteSprite.Draw(dl, ax, ground, pose, colors, sk.Facing, 0, a.PlayerIndex + 1);
        if (sk.Phase == TurnPhase.Active || sk.Phase == TurnPhase.Result)
        {
            int gun = sk.Facing < 0 ? 0 : 1;
            var hand = AthleteSprite.NearHand(pose);
            var grip = new Vec2(ax + hand.X * sk.Facing, ground - hand.Y);
            var sight = new Vec2(SkeetSimulation.SightX(gun) * Layout.PxPerMeterX, ground - Rules.SkeetSightHeight * Layout.SkeetPxPerMeterY);
            var dir = sight - grip;
            double len = Math.Max(1, dir.Length);
            dir = dir * (1 / len);
            var muzzle = grip + dir * 14;
            dl.Line(grip - dir * 3, muzzle, 1.8, Palette.Gun);
            dl.Line(grip - dir * 3, grip, 2.4, Palette.Horse);
            if (sk.MuzzleFlash(gun))
            {
                dl.FillCircle(muzzle.X + dir.X * 2, muzzle.Y + dir.Y * 2, 2.6, Palette.Flash);
                dl.FillCircle(muzzle.X + dir.X * 3, muzzle.Y + dir.Y * 3, 1.3, Palette.White);
            }
        }
        foreach (var c in sk.Critters) Stadium.DrawCritter(dl, c, c.X * Layout.PxPerMeterX, ground, Layout.SkeetPxPerMeterY);
        dl.PopClip();
        Stadium.DrawStands(dl, 0, time);
        Stadium.DrawWall(dl, loc, loc[sk.Kind.Key()], game.Round);
        Hud.DrawSpeedBar(dl, game, sk.SpeedReadout(a.PlayerIndex),
            loc.Format("hud.target", Math.Min(sk.Launched, Rules.SkeetTargets), Rules.SkeetTargets) + "   " + loc.Format("hud.streak", sk.Streak),
            Rules.SkeetTargets * 150, loc["hud.hits"] + "=", sk.Hits.ToString());
        PixelFont.Draw(dl, Screen.Width - 6, Layout.FieldTop + 4, $"{sk.Hits} {loc["hud.hits"]}", Palette.White, 1, TextAlign.Right);
        DrawTurnBanner(dl, game, sk);
    }

    // ------------------------------------------------------------------ vault

    private static void DrawVault(DrawList dl, Game game, VaultSimulation v, double time)
    {
        var loc = game.Localizer;
        var a = v.CurrentAthlete;
        double camera = Layout.CameraFor(a.X, 0, v.HorseEnd + 6.5 - Screen.Width / Layout.PxPerMeterX);
        double ground = Layout.FieldTop + 62;
        Stadium.DrawVaultField(dl, camera, v.BoardX, v.HorseStart, v.HorseEnd, Rules.VaultHorseHeight, ground);
        dl.PushClip(0, Layout.FieldTop, Screen.Width, Layout.FieldBottom - Layout.FieldTop);
        foreach (var c in v.Critters) Stadium.DrawCritter(dl, c, Layout.ToScreenX(c.X, camera), ground);
        double ax = Layout.ToScreenX(a.X, camera);
        // the sprite turns about its middle, so upside down the hands end up just under the anchor: lift it a
        // touch as the body turns over so they rest on the horse top instead of sinking into the padding
        double lift = v.State is VaultState.PreFlight or VaultState.OnHorse ? 3 * Math.Clamp(a.Rotation / 180, 0, 1) : 0;
        double ay = ground - a.Y * Layout.PxPerMeterY - lift;
        AthleteSprite.Draw(dl, ax, ay, a, time);
        if (v.State == VaultState.OnHorse)
            Hud.DrawPrompt(dl, ax, Layout.FieldTop + 6, loc["hud.push"], Palette.HudYellow, 1 - Math.Clamp(v.HorseTime / Rules.VaultPushAuto, 0, 1));
        else if (v.StickWindowOpen)
            Hud.DrawPrompt(dl, Math.Clamp(ax, 24, Screen.Width - 24), Layout.FieldTop + 6, loc["hud.land"], Palette.HudGreen);
        dl.PopClip();
        Stadium.DrawStands(dl, camera * Layout.PxPerMeterX, time);
        Stadium.DrawWall(dl, loc, loc[v.Kind.Key()], game.Round);
        bool flying = v.State is VaultState.PreFlight or VaultState.OnHorse or VaultState.Flight or VaultState.Landed;
        if (flying)
        {
            // off the board the bar counts twists, not speed
            string twists = v.Twists.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            Hud.DrawSpeedBar(dl, game, v.SpeedReadout(a.PlayerIndex), null, Rules.VaultMaxTwists * 250, loc["hud.twists"] + "=", twists);
        }
        else Hud.DrawSpeedBar(dl, game, v.SpeedReadout(a.PlayerIndex));
        DrawFieldBanner(dl, game, v);
    }

    // ------------------------------------------------------------------ archery

    /// <summary>The archer's elevation with one decimal ("5.0°" is the ideal): green around it, yellow elsewhere.</summary>
    private static void DrawElevationBox(DrawList dl, double cx, double y, double elevation)
    {
        const double w = 34, h = 11;
        bool ideal = Math.Abs(elevation - Rules.ArcheryIdealAngle) <= 1.0;
        dl.FillRect(cx - w / 2, y, w, h, Palette.Black);
        dl.FillRect(cx - w / 2, y, w, 1, Palette.HudCyan);
        dl.FillRect(cx - w / 2, y + h - 1, w, 1, Palette.HudCyan);
        dl.FillRect(cx - w / 2, y, 1, h, Palette.HudCyan);
        dl.FillRect(cx + w / 2 - 1, y, 1, h, Palette.HudCyan);
        string text = elevation.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "°";
        PixelFont.Draw(dl, cx, y + 2, text, ideal ? Palette.HudGreen : Palette.HudYellow, 1, TextAlign.Center);
    }

    private static void DrawArchery(DrawList dl, Game game, ArcherySimulation ar, double time)
    {
        var loc = game.Localizer;
        var a = ar.CurrentAthlete;
        double ground = Layout.FieldTop + 86;
        double shooterX = 24;
        double targetX = shooterX + ar.TargetX * Layout.ArcheryPxPerMeter;
        double targetCy = ground - ar.TargetY * Layout.ArcheryPxPerMeter;
        Stadium.DrawArcheryRange(dl, shooterX, targetX, targetCy, ground);
        dl.PushClip(0, Layout.FieldTop, Screen.Width, Layout.FieldBottom - Layout.FieldTop);
        // arrows already in the target move with it
        foreach (var st in ar.Stuck)
            Stadium.DrawArrow(dl, targetX - 1, targetCy - st.Offset * Layout.ArcheryPxPerMeter, 0, 9);
        var pose = AthleteSprite.PoseFor(a.Pose, a.AnimPhase, time);
        AthleteSprite.Draw(dl, shooterX, ground, pose, AthleteColors.For(a), 1, 0, a.PlayerIndex + 1);
        // the bow in the near hand, tilted by the aim angle
        var hand = AthleteSprite.NearHand(pose);
        var grip = new Vec2(shooterX + hand.X, ground - hand.Y);
        double bowAngle = ar.State == ArcheryState.Aim ? -ar.BowAngle : 0;
        var up = Vec2.FromAngle(bowAngle - 90);
        var fwd = Vec2.FromAngle(bowAngle);
        var bow = new Vec2[9];
        for (int i = 0; i <= 8; i++)
        {
            double t = i / 8.0 * 2 - 1;
            bow[i] = grip + up * (t * 9) + fwd * (3.5 * (1 - t * t));
        }
        dl.Polyline(1.2, Palette.Bow, bow);
        dl.Line(bow[0], bow[8], 0.5, Palette.White);
        var nocked = new Vec2(grip.X + fwd.X * 7, grip.Y + fwd.Y * 7);
        if (ar.State == ArcheryState.Aim) Stadium.DrawArrow(dl, nocked.X, nocked.Y, bowAngle, 10);
        if (ar.ArrowVisible)
        {
            // the simulated path starts at the bow height, the drawn bow sits in the archer's hand: blend one
            // into the other over the first metre so the arrow leaves the bow instead of appearing beside it
            double sx = shooterX + ar.ArrowX * Layout.ArcheryPxPerMeter;
            double sy = ground - ar.ArrowY * Layout.ArcheryPxPerMeter;
            double blend = Math.Clamp(ar.ArrowX / 1.0, 0, 1);
            sx = nocked.X + (sx - nocked.X) * blend;
            sy = nocked.Y + (sy - nocked.Y) * blend;
            Stadium.DrawArrow(dl, sx, sy, -ar.ArrowAngle, 10);
        }
        // the points of the last arrow, over the target and under the running total
        if (ar.State == ArcheryState.Scored)
        {
            string text = ar.LastPoints > 0 ? ar.LastPoints.ToString() : loc["hud.miss"];
            PixelFont.Draw(dl, targetX, Layout.FieldTop + 18, text, ar.LastPoints >= 9 ? Palette.HudYellow : ar.LastPoints > 0 ? Palette.White : Palette.HudRed, 1.3, TextAlign.Center);
            // a bullseye: the arcade's "NICE", flashing in the middle of the range
            if (ar.Nice)
                Hud.DrawBanner(dl, loc["hud.nice"], (int)(time * 8) % 2 == 0 ? Palette.HudYellow : Palette.White, Layout.FieldTop + 44, 1.3);
        }
        dl.PopClip();
        Stadium.DrawStands(dl, 0, time);
        Stadium.DrawWall(dl, loc, loc[ar.Kind.Key()], game.Round);
        // wind box, top left, as wide as its words (VIENTO is longer than WIND)
        string windArrow = ar.WindLevel > 0 ? "↑" : ar.WindLevel < 0 ? "↓" : "-";
        string windLabel = loc["hud.wind"];
        string windValue = windArrow + " " + Math.Abs(ar.WindLevel); // 0 to 7, like the arcade
        double windW = 3 + PixelFont.Measure(windLabel, 0.7) + 5 + PixelFont.Measure(windValue, 0.7) + 3;
        dl.FillRect(6, Layout.FieldTop + 4, windW, 11, Palette.Black);
        PixelFont.Draw(dl, 9, Layout.FieldTop + 6, windLabel, Palette.HudCyan, 0.7);
        PixelFont.Draw(dl, 6 + windW - 3, Layout.FieldTop + 6, windValue, Palette.White, 0.7, TextAlign.Right);
        Hud.DrawSpeedBar(dl, game, ar.SpeedReadout(a.PlayerIndex), loc.Format("hud.arrow", Math.Min(ar.ArrowIndex + 1, Rules.ArcheryArrows), Rules.ArcheryArrows), Rules.ArcheryArrows * 10 * 20, loc["hud.pts"] + "=", ar.Points.ToString());
        PixelFont.Draw(dl, Screen.Width - 6, Layout.FieldTop + 4, $"{ar.Points} {loc["hud.pts"]}", Palette.White, 1, TextAlign.Right);
        if (ar.ShowAngle) DrawElevationBox(dl, shooterX + 30, Layout.FieldBottom - 13, ar.Angle);
        DrawTurnBanner(dl, game, ar);
    }

    // ------------------------------------------------------------------ triple jump

    private static void DrawTripleJump(DrawList dl, Game game, TripleJumpSimulation tj, double time)
    {
        var loc = game.Localizer;
        var a = tj.CurrentAthlete;
        double camera = Layout.CameraFor(a.X, 0, tj.PitStart + 10.5 - Screen.Width / Layout.PxPerMeterX);
        double ground = Layout.FieldTop + 58;
        Stadium.DrawTripleJumpField(dl, camera, tj.BoardX, Rules.TripleJumpPitStart, tj.Landings);
        dl.PushClip(0, Layout.FieldTop, Screen.Width, Layout.FieldBottom - Layout.FieldTop);
        foreach (var c in tj.Critters)
        {
            if (c.Kind == "ufo") DrawTripleJumpUfo(dl, c, Layout.ToScreenX(c.X, camera), ground);
            else Stadium.DrawCritter(dl, c, Layout.ToScreenX(c.X, camera), ground);
        }
        double ax = Layout.ToScreenX(a.X, camera);
        AthleteSprite.Draw(dl, ax, ground - a.Y * Layout.PxPerMeterY, a, time);
        if (tj.State == TripleJumpState.Contact)
            Hud.DrawPrompt(dl, Math.Clamp(ax, 24, Screen.Width - 24), Layout.FieldTop + 6, loc["hud.press"], Palette.HudYellow, tj.ContactLeft);
        dl.PopClip();
        Stadium.DrawStands(dl, camera * Layout.PxPerMeterX, time);
        Stadium.DrawWall(dl, loc, loc[tj.Kind.Key()], game.Round);
        string phase = tj.Phase == AttemptPhase.Active && tj.State != TripleJumpState.Approach
            ? loc[tj.JumpPhase switch { 0 => "hud.hop", 1 => "hud.step", _ => "hud.jump" }]
            : string.Empty;
        Hud.DrawSpeedBar(dl, game, a.Runner.SpeedCm, phase.Length > 0 ? phase : null);
        if (tj.ShowAngle) Hud.DrawAngleBox(dl, Math.Clamp(ax, 20, Screen.Width - 20), Layout.FieldBottom - 13, tj.Angle);
        DrawFieldBanner(dl, game, tj);
    }

    /// <summary>The hidden visitor of the triple jump (35, 41 and 45 degrees): a flat saucer crossing the sky with its prize.</summary>
    private static void DrawTripleJumpUfo(DrawList dl, FieldCritter c, double sx, double groundY)
    {
        double x = sx + c.Age * 22;
        double y = groundY - c.Y * Layout.PxPerMeterY + Math.Sin(c.Age * 9) * 1.5;
        dl.FillEllipse(x, y - 2.2, 3.4, 2.6, Palette.HudCyan);
        dl.FillEllipse(x, y, 8.5, 2.2, Palette.LightGrey);
        dl.FillRect(x - 8.5, y - 0.4, 17, 0.9, Palette.DarkGrey);
        bool blink = (int)(c.Age * 10) % 2 == 0;
        for (int i = -1; i <= 1; i++) dl.FillRect(x + i * 5 - 0.6, y + 0.8, 1.2, 1.1, (i == 0) == blink ? Palette.HudYellow : Palette.HudRed);
        PixelFont.Draw(dl, x, y - 12, Rules.TripleJumpSecretPoints.ToString(), Palette.HudYellow, 0.8, TextAlign.Center);
    }

    // ------------------------------------------------------------------ weightlifting

    private static void DrawWeightlifting(DrawList dl, Game game, WeightliftingSimulation wl, double time)
    {
        var loc = game.Localizer;
        var a = wl.CurrentAthlete;
        double ground = Layout.FieldTop + 84;
        double ax = Screen.Width / 2;
        bool live = wl.Phase is AttemptPhase.Active or AttemptPhase.Result;
        Stadium.DrawLiftingPlatform(dl, ground, live ? wl.Lights : 0);
        dl.PushClip(0, Layout.FieldTop, Screen.Width, Layout.FieldBottom - Layout.FieldTop);
        foreach (var c in wl.Critters)
        {
            if (c.Kind == "girls") DrawLiftBonusGirls(dl, c, ax, ground);
        }
        var pose = AthleteSprite.PoseFor(a.Pose, a.AnimPhase, time);
        // from the floor to the chest the lifter unfolds with the bar: bent over it with both feet on the
        // platform, then the squat of the clean (the long jump's landing pose used before left him floating)
        if (live && wl.State is LiftState.Ready or LiftState.Clean && a.Pose is Pose.Land or Pose.Clean)
            pose = BodyPose.Mix(AthleteSprite.LiftPull, AthleteSprite.PoseFor(Pose.Clean, 0, time), Math.Clamp(wl.BarHeight, 0, 1));
        // as in the arcade the lifter flashes when it is time to press for the jerk
        bool flash = wl.JerkPrompt && (int)(time * 12) % 2 == 0;
        var colors = AthleteColors.For(a);
        if (!flash) AthleteSprite.Draw(dl, ax, ground, pose, colors, 1, a.Rotation, a.PlayerIndex + 1);
        // the bar follows the hands: on the floor (0), at the chest (1) or overhead (2), and falls back after a good lift
        double h = live ? wl.BarHeight : 0;
        double barY = ground - 5.5 - (h <= 1 ? h * 11 : 11 + (h - 1) * 13.5);
        bool overhead = live && (wl.State == LiftState.Hold && wl.DriveFraction >= 0.45 || wl.State == LiftState.Lifted && wl.BarFall <= 0);
        double barX = ax + (overhead ? 0 : 3);
        // the arms shake while the bar is still fighting its way up
        double shake = live && wl.State == LiftState.Hold && !wl.Overhead ? Math.Sin(time * 40) * 0.6 : 0;
        Stadium.DrawBarbell(dl, barX + shake, barY, 0, wl.Weight);
        if (live && wl.State == LiftState.Select)
        {
            double my = Layout.FieldTop + 8;
            Hud.DrawPrompt(dl, ax, my, loc["hud.select_weight"], Palette.HudYellow);
            PixelFont.Draw(dl, ax, my + 16, $"{Math.Round(wl.Weight)} {loc["hud.kg"]}", Palette.White, 1.4, TextAlign.Center);
            PixelFont.Draw(dl, ax, my + 31, loc["hud.select_weight_help"], Palette.HudCyan, 0.7, TextAlign.Center);
        }
        else if (wl.JerkPrompt) Hud.DrawPrompt(dl, ax, Layout.FieldTop + 10, loc["hud.press"], Palette.HudYellow, wl.JerkWindowLeft);
        else if (live && wl.State == LiftState.Hold)
            PixelFont.Draw(dl, ax, Layout.FieldTop + 12, loc[wl.Overhead ? "hud.hold" : "hud.push"], (int)(time * 8) % 2 == 0 ? Palette.HudYellow : Palette.White, 1.1, TextAlign.Center);
        else if (live && wl.State == LiftState.Lifted)
            PixelFont.Draw(dl, ax, Layout.FieldTop + 12, loc["hud.good_lift"], Palette.HudGreen, 1.2, TextAlign.Center);
        else if (live && wl.State == LiftState.Dropped)
            PixelFont.Draw(dl, ax, Layout.FieldTop + 12, loc["hud.no_lift"], Palette.HudRed, 1.2, TextAlign.Center);
        dl.PopClip();
        Stadium.DrawStands(dl, 0, time);
        Stadium.DrawWall(dl, loc, loc[wl.Kind.Key()], game.Round);
        // weight on the bar, top right
        PixelFont.Draw(dl, Screen.Width - 6, Layout.FieldTop + 4, $"{loc["hud.weight"]} {Math.Round(wl.Weight)} {loc["hud.kg"]}", Palette.White, 0.9, TextAlign.Right);
        string? label = wl.State == LiftState.Clean ? $"{(int)Math.Ceiling(wl.CleanTimeLeft)}" : null;
        Hud.DrawSpeedBar(dl, game, wl.SpeedReadout(a.PlayerIndex), label, 1500, loc["hud.power"] + "=");
        DrawFieldBanner(dl, game, wl);
    }

    /// <summary>The hidden bonus of the lift (both RUN buttons as the bar lands): three girls walk on with the prize sign.</summary>
    private static void DrawLiftBonusGirls(DrawList dl, FieldCritter c, double cx, double groundY)
    {
        double slide = Math.Min(1, c.Age * 2.5);
        double baseX = cx + 46 + (1 - slide) * 60;
        for (int i = 0; i < 3; i++)
        {
            double x = baseX + i * 9;
            double bob = (int)(c.Age * 6 + i) % 2 == 0 ? 0 : 1;
            double y = groundY - bob;
            dl.FillRect(x - 1.6, y - 4, 1.2, 4, Palette.Skin);
            dl.FillRect(x + 0.4, y - 4, 1.2, 4, Palette.Skin);
            dl.FillPolygon(i == 1 ? Palette.HudCyan : Palette.HudPink, new Vec2(x - 3.2, y - 4), new Vec2(x + 3.2, y - 4), new Vec2(x + 1.6, y - 10), new Vec2(x - 1.6, y - 10));
            dl.FillRect(x - 3.4, y - 14, 1, 5, Palette.Skin);
            dl.FillRect(x + 2.4, y - 14, 1, 5, Palette.Skin);
            dl.FillCircle(x, y - 12, 2, Palette.Skin);
            dl.FillRect(x - 2.2, y - 14.4, 4.4, 1.6, i == 1 ? Palette.HairBlack : Palette.HairBrown);
        }
        double sx = baseX + 9, sy = groundY - 24;
        dl.FillRect(sx - 15, sy, 30, 9, Palette.White);
        dl.FillRect(sx - 14, sy + 1, 28, 7, Palette.Black);
        PixelFont.Draw(dl, sx, sy + 2, Rules.BonusPoints.ToString(), Palette.HudYellow, 0.8, TextAlign.Center);
    }

    /// <summary>Banners of a one-turn event: READY before the turn, then the usual banners.</summary>
    private static void DrawTurnBanner(DrawList dl, Game game, TurnEventSimulation sim)
    {
        var loc = game.Localizer;
        if (sim.Phase == TurnPhase.Announce)
        {
            Hud.DrawBanner(dl, loc.Format("hud.player", sim.CurrentAthlete.PlayerIndex + 1) + " " + sim.CurrentAthlete.Name, Palette.HudCyan, Layout.FieldTop + 30, 1);
            Hud.DrawBanner(dl, sim.TriesPerAthlete > 1 ? loc[$"hud.try{sim.CurrentTry}"] : loc["banner.ready"], Palette.HudYellow, Layout.FieldTop + 46, 1.3);
            return;
        }
        DrawFieldBanner(dl, game, sim);
    }

    // ------------------------------------------------------------------ pole vault

    // The vault is three times as tall as a high jump, so the scene has its own scale: close to square
    // pixels per metre, which keeps the pole the same length whether it is carried or standing up.
    private const double PoleVaultPxX = 12;
    private const double PoleVaultPxY = 10.5;
    private const double PoleVaultBarScreenX = 150;
    private const double PoleVaultMatTopPx = 11;

    private static void DrawPoleVault(DrawList dl, Game game, PoleVaultSimulation pv, double time)
    {
        var loc = game.Localizer;
        var a = pv.CurrentAthlete;
        double camera = Math.Clamp(a.X - Layout.FollowPx / PoleVaultPxX, Rules.PoleVaultApproachStart - 1.5, -PoleVaultBarScreenX / PoleVaultPxX);
        double ground = Layout.FieldTop + 90;
        double top = Layout.FieldTop, h = Layout.FieldBottom - Layout.FieldTop;
        double SX(double m) => (m - camera) * PoleVaultPxX;
        double SY(double m) => ground - m * PoleVaultPxY;

        dl.PushClip(0, top, Screen.Width, h);
        Stadium.DrawGrass(dl, top, h, camera * PoleVaultPxX / Layout.PxPerMeterX);
        double barX = SX(0);
        double boxL = SX(Rules.PoleVaultBoxX - Rules.PoleVaultBoxHalfWidth), boxR = SX(Rules.PoleVaultBoxX + Rules.PoleVaultBoxHalfWidth);

        // runway up to the box, with a tick every two metres
        const double laneTop = -3, laneH = 8;
        dl.FillRect(0, ground + laneTop, Math.Max(0, boxR), laneH, Palette.Track);
        dl.FillRect(0, ground + laneTop, Math.Max(0, boxR), 0.8, Palette.LaneLine);
        dl.FillRect(0, ground + laneTop + laneH - 0.8, Math.Max(0, boxR), 0.8, Palette.LaneLine);
        for (double m = Math.Floor(camera / 2) * 2; m < Rules.PoleVaultBoxX - 1; m += 2)
        {
            double sx = SX(m);
            if (sx >= -2 && sx <= Screen.Width) dl.FillRect(sx, ground + laneTop + 1, 0.8, 2, Palette.LaneLine);
        }

        // the box: a silver trap sunk into the end of the runway, deepest at the stop board, centre marked
        dl.FillRect(boxL, ground + laneTop + 0.8, boxR - boxL, laneH - 1.6, Palette.LightGrey);
        dl.FillPolygon(Palette.Grey, new Vec2(boxL, ground + laneTop + 0.8), new Vec2(boxR, ground + laneTop + 0.8), new Vec2(boxR, ground + 1.5));
        dl.FillRect(boxR - 1, ground + laneTop + 0.8, 1.2, laneH - 1.6, Palette.DarkGrey);
        double boxC = SX(Rules.PoleVaultBoxX);
        dl.FillRect(boxC - 0.5, ground + laneTop + 0.8, 1, laneH - 1.6, pv.PerfectPlant ? Palette.HudYellow : Palette.White);

        // far upright, behind everything
        double barPx = pv.BarHeight * PoleVaultPxY;
        double postTop = ground - barPx - 4;
        const double farDx = 13, farDy = -5;
        dl.FillRect(barX + farDx - 0.7, postTop + farDy + 2, 1.4, ground + farDy - (postTop + farDy + 2), Palette.Upright.Darker(0.8));

        // landing mat: a big padded box, the top face lighter than the front, with the cushion seams
        double matL = SX(Rules.PoleVaultMatStart), matR = SX(Rules.PoleVaultMatEnd);
        dl.FillPolygon(Palette.MatDark, new Vec2(matL - 2, ground - 4), new Vec2(matR, ground - 4), new Vec2(matR + 2, ground + 7), new Vec2(matL - 2, ground + 7));
        dl.FillPolygon(Palette.Mat, new Vec2(matL + 2, ground - PoleVaultMatTopPx - 3), new Vec2(matR - 2, ground - PoleVaultMatTopPx - 3), new Vec2(matR, ground - 4), new Vec2(matL - 2, ground - 4));
        for (int k = 1; k < 5; k++)
        {
            double sx = matL - 2 + k * (matR - matL + 2) / 5;
            dl.Line(sx + 1, ground - PoleVaultMatTopPx - 3, sx, ground + 7, 0.5, Palette.MatDark.Darker(0.8));
        }
        dl.Line(matL - 2, ground - 4, matR, ground - 4, 0.6, Palette.MatDark.Darker(0.7));

        // near upright with its base plate and height ticks every 10 cm around the bar
        dl.FillRect(barX - 3, ground - 1, 6, 1.4, Palette.UprightBase);
        dl.FillRect(barX - 1, postTop, 2, ground - postTop, Palette.Upright);
        for (int i = -2; i <= 2; i++)
        {
            double ty = ground - (pv.BarHeight + i * 0.1) * PoleVaultPxY;
            dl.FillRect(barX + 1, ty, i == 0 ? 2.2 : 1.2, 0.6, Palette.Black);
        }

        // bar between the two uprights (seen at an angle), or tumbling onto the mat
        double barY = ground - barPx;
        if (pv.BarFallAnim <= 0)
        {
            dl.Line(barX, barY, barX + farDx, barY + farDy, 1.4, Palette.Bar);
            dl.Line(barX + 4, barY + farDy * 4 / farDx, barX + 8, barY + farDy * 8 / farDx, 1.4, Palette.FlagRed);
        }
        else
        {
            double g = pv.BarFallAnim * pv.BarFallAnim;
            double nearDrop = Math.Min(1, pv.BarFallAnim * 1.3);
            double matY = ground - PoleVaultMatTopPx - 1;
            var b0 = new Vec2(barX + 6 + nearDrop * 6, barY + (matY - barY) * nearDrop * nearDrop);
            var b1 = new Vec2(barX + farDx + 6 + g * 10, barY + farDy + (matY - 1 - barY - farDy) * g);
            dl.Line(b0, b1, 1.4, Palette.Bar);
            var mid = (b0 + b1) * 0.5;
            dl.FillCircle(mid.X, mid.Y, 1.1, Palette.FlagRed);
        }
        PixelFont.Draw(dl, barX + farDx + 4, postTop + farDy + 1, Stadium.FormatMeters(pv.BarHeight), Palette.White, 0.5, TextAlign.Left);

        foreach (var c in pv.Critters) Stadium.DrawCritter(dl, c, SX(c.X), ground + 1);

        // ---- the vaulter and his pole
        double ax = SX(a.X);
        bool onPole = pv.State == PoleVaultState.Swing;
        bool carrying = pv.State is PoleVaultState.Ready or PoleVaultState.Approach or PoleVaultState.Planting
            || (pv.State == PoleVaultState.Missed && !pv.PolePlanted);
        var colors = AthleteColors.For(a);
        if (carrying)
        {
            // both hands on the pole: low at the hip while running, stretched overhead at the plant
            double pl = pv.PlantProgress;
            var pose = AthleteSprite.PoseFor(a.Pose, a.AnimPhase, time);
            bool dropped = pv.State == PoleVaultState.Missed;
            if (!dropped)
                pose = pose with { ArmNear = 35 + 135 * pl, ElbowNear = 55 * (1 - pl), ArmFar = -35 + 195 * pl, ElbowFar = 80 * (1 - pl) };
            var tip = new Vec2(SX(pv.TipX), SY(pv.TipHeight) + (pv.TipHeight <= 0 ? 1 : 0));
            var grip = dropped ? new Vec2(tip.X - Rules.PoleVaultGripLength * PoleVaultPxX, ground + 1) : new Vec2(ax + 2, SY(pv.HandHeight + a.Y));
            DrawPole(dl, tip, grip, 0);
            AthleteSprite.Draw(dl, ax, SY(a.Y), pose, colors, 1, a.Rotation, a.PlayerIndex + 1);
        }
        else
        {
            var tip = new Vec2(SX(pv.TipX), ground + 1);
            if (onPole)
            {
                var (gx, gy) = pv.Grip;
                DrawPole(dl, tip, new Vec2(SX(gx), SY(gy)), pv.PoleBend);
            }
            else if (pv.PolePlanted)
            {
                // let go: the pole springs straight and topples back onto the runway
                double t = pv.TimeSinceRelease;
                double ang = Math.Max(3, Math.Min(100, pv.PoleAngle) - 8 * t - 75 * t * t) * Math.PI / 180.0;
                var end = new Vec2(tip.X - Math.Cos(ang) * Rules.PoleVaultGripLength * PoleVaultPxX, tip.Y - Math.Sin(ang) * Rules.PoleVaultGripLength * PoleVaultPxY);
                DrawPole(dl, tip, end, 0);
            }
            bool standingOnMat = pv.OnMat && pv.State is PoleVaultState.Landed or PoleVaultState.Missed && pv.OnMat;
            double ay = SY(a.Y) - (standingOnMat ? PoleVaultMatTopPx : 0);
            AthleteSprite.Draw(dl, ax, ay, AthleteSprite.PoseFor(a.Pose, a.AnimPhase, time), colors, 1, a.Rotation, a.PlayerIndex + 1);
        }
        dl.PopClip();

        Stadium.DrawStands(dl, camera * PoleVaultPxX, time);
        Stadium.DrawWall(dl, loc, loc[pv.Kind.Key()], game.Round, camera * PoleVaultPxX, time);
        Hud.DrawSpeedBar(dl, game, a.Runner.SpeedCm, $"{loc["hud.bar"]} {Stadium.FormatMeters(pv.BarHeight)}");
        // the pole's angle while he hangs from it: 90 is the moment to let go
        if (pv.ShowAngle && onPole) Hud.DrawAngleBox(dl, 36, Layout.FieldTop + 8, pv.Angle);
        DrawFieldBanner(dl, game, pv);
    }

    /// <summary>The pole from its tip to the top hand (and a little beyond), bowed away from the vaulter by <paramref name="bend"/> (0..1).</summary>
    private static void DrawPole(DrawList dl, Vec2 tip, Vec2 grip, double bend)
    {
        var d = grip - tip;
        var end = grip + d * 0.09;
        if (bend <= 0.01)
        {
            dl.Line(tip, end, 1.3, Palette.Javelin);
        }
        else
        {
            // quadratic curve whose belly pushes towards the pit
            var ctrl = (tip + end) * 0.5 + new Vec2(-d.Y, d.X) * (0.42 * bend);
            const int n = 10;
            var pts = new Vec2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                double t = (double)i / n;
                pts[i] = tip * ((1 - t) * (1 - t)) + ctrl * (2 * t * (1 - t)) + end * (t * t);
            }
            dl.Polyline(1.3, Palette.Javelin, pts);
        }
        dl.Line(end - d * 0.14, end, 1.7, Palette.HudRed); // grip tape
    }

    private static void DrawFieldBanner(DrawList dl, Game game, EventSimulation sim)
    {
        var loc = game.Localizer;
        if (sim.Banner == BannerKind.None) return;
        if (sim.Banner == BannerKind.Mark)
        {
            double y = Layout.FieldTop + 10;
            double w = 74, h = 15;
            dl.FillRect(Screen.Width / 2 - w / 2, y, w, h, Palette.Black);
            dl.FillRect(Screen.Width / 2 - w / 2, y, w, 0.8, Palette.HudYellow);
            dl.FillRect(Screen.Width / 2 - w / 2, y + h - 0.8, w, 0.8, Palette.HudYellow);
            Hud.DrawMark(dl, Screen.Width / 2, y + 3.5, sim.Kind, sim.BannerValue, loc, Palette.HudYellow, Palette.HudGreen, 1.2, TextAlign.Center);
            return;
        }
        var color = sim.Banner is BannerKind.Foul or BannerKind.WrongDirection or BannerKind.Dizzy ? Palette.HudRed : Palette.HudYellow;
        Hud.DrawBanner(dl, Hud.BannerText(sim, loc), color, Layout.FieldTop + 12, 1.3);
    }
}
