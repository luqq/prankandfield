using PrankAndField.Core;
using PrankAndField.Core.Events;
using PrankAndField.Core.Localization;
using PrankAndField.Engine.Graphics;

namespace PrankAndField.Engine.Rendering;

/// <summary>
/// Draws the stadium furniture: the grandstand under its roof, the wall with advertising boards, the
/// electronic board and the flags, lanes and sectors. Everything is flat colour with hard edges, like the
/// 1983 arcade: no gradients, no glows, no translucent shadows.
/// </summary>
public static partial class Stadium
{
    /// <summary>Studio name on the board of the open-air backdrop.</summary>
    private const string AdStudio = "HIRYU SOFT";

    private static uint Hash(int a, int b)
    {
        uint h = (uint)(a * 374761393) ^ (uint)(b * 668265263);
        h ^= h >> 13;
        h *= 1274126177;
        h ^= h >> 16;
        return h;
    }

    private static double Mod(double v, double m)
    {
        double r = v % m;
        return r < 0 ? r + m : r;
    }

    /// <summary>Points of a circular arc (screen angles in degrees, 0 = right, 90 = down) for a polyline.</summary>
    internal static Vec2[] ArcPoints(double cx, double cy, double r, double startDeg, double endDeg, int segments = 12)
    {
        var pts = new Vec2[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            double a = (startDeg + (endDeg - startDeg) * i / segments) * Math.PI / 180.0;
            pts[i] = new Vec2(cx + Math.Cos(a) * r, cy + Math.Sin(a) * r);
        }
        return pts;
    }

    /// <summary>
    /// Grandstand of the 1983 arcade: teal terraces with white rails, packed with rows of spectators (dark hair,
    /// a face and a bright shirt each), scrolling at half speed. A few of them jump and cameras flash now and then.
    /// </summary>
    public static void DrawStands(DrawList dl, double scrollPx, double time)
    {
        double top = Layout.StandsTop, bottom = Layout.StandsBottom;
        dl.FillRect(0, top, Screen.Width, 1.5, Palette.AquaDark);
        dl.FillRect(0, top + 1.5, Screen.Width, bottom - top - 1.5, Palette.StandRow);
        const int rows = 4;
        double terraceTop = top + 1.5;
        double rowH = (bottom - terraceTop) / rows;
        double offset = Mod(scrollPx * 0.5, 4.0);
        int baseCol = (int)Math.Floor(scrollPx * 0.5 / 4.0);
        for (int r = 0; r < rows; r++)
        {
            double y = terraceTop + r * rowH;
            dl.FillRect(0, y + rowH - 0.8, Screen.Width, 0.8, Palette.Rail);
            for (int c = -1; c <= Screen.Width / 4 + 1; c++)
            {
                int worldCol = baseCol + c;
                uint hsh = Hash(worldCol, r);
                var shirt = Palette.Crowd[hsh % (uint)Palette.Crowd.Length];
                bool waver = (hsh >> 8) % 11 == 0;
                double bob = waver ? Math.Floor(Math.Abs(Math.Sin(time * 5 + hsh % 13)) * 1.6) : 0;
                double x = c * 4 - offset + (r % 2) * 2;
                dl.FillRect(x, y + 0.3 - bob, 2, 1, Palette.Black);
                dl.FillRect(x, y + 1.3 - bob, 2, 1.2, Palette.CrowdSkin[0]);
                dl.FillRect(x - 0.5, y + 2.5 - bob, 3, rowH - 3.3 + bob, shirt);
                // camera flashes: a handful of photographers, each firing a white pixel for a tenth of a second now and then
                if ((hsh >> 20) % 23 == 0 && Mod(time * 0.9 + hsh % 17, 7) < 0.1) dl.FillRect(x, y, 2, 2, Palette.White);
            }
        }
    }

    /// <summary>
    /// The wall between the stands and the field, as in the 1983 arcade: plain lilac concrete with the event
    /// name painted in black and a flag at each end.
    /// </summary>
    public static void DrawWall(DrawList dl, Localizer loc, string eventName, int round, double scrollPx = 0, double time = 0)
    {
        double top = Layout.WallTop, h = Layout.WallBottom - Layout.WallTop;
        dl.FillRect(0, top, Screen.Width, h, Palette.Wall);
        dl.FillRect(0, top, Screen.Width, 1, Palette.WallDark);
        dl.FillRect(0, top + h - 1.2, Screen.Width, 1.2, Palette.Black);
        double textW = PixelFont.CanDraw(eventName) ? PixelFont.Measure(eventName, 1) : eventName.Length * PixelFont.CellW;
        double textSize = Math.Min(1, (Screen.Width - 64) / Math.Max(textW, 1));
        double ty = top + (h - 1 - PixelFont.GlyphH * textSize) / 2 + 0.4;
        PixelFont.Draw(dl, Screen.Width / 2, ty, eventName, Palette.Black, textSize, TextAlign.Center);
        DrawFlag(dl, 8, top + 2.5, round, time);
        DrawFlag(dl, Screen.Width - 22, top + 2.5, round + 1, time + 1.3);
    }

    private static void DrawFlag(DrawList dl, double x, double y, int variant, double time)
    {
        const int slices = 8;
        const double w = 12, h = 8;
        dl.FillRect(x - 0.8, y - 1.5, 0.8, h + 4, Palette.LightGrey);
        Vec2[] Band(double y0, double y1)
        {
            var pts = new Vec2[2 * (slices + 1)];
            for (int s = 0; s <= slices; s++)
            {
                double wave = Math.Sin(time * 6 + s * 0.8) * 0.8 * (s / (double)slices);
                pts[s] = new Vec2(x + s * w / slices, y + y0 + wave);
                pts[2 * slices + 1 - s] = new Vec2(x + s * w / slices, y + y1 + wave);
            }
            return pts;
        }
        switch (variant % 3)
        {
            case 0: // red disc
                dl.FillPolygon(Palette.White, Band(0, h));
                dl.FillCircle(x + 6, y + 4, 2.4, Palette.FlagRed);
                break;
            case 1: // tricolour bands
                dl.FillPolygon(Palette.FlagRed, Band(0, h / 3));
                dl.FillPolygon(Palette.FlagYellow, Band(h / 3, 2 * h / 3));
                dl.FillPolygon(Palette.FlagRed, Band(2 * h / 3, h));
                break;
            default: // stripes and canton
                dl.FillPolygon(Palette.White, Band(0, h));
                for (int i = 0; i < 4; i++) dl.FillPolygon(Palette.FlagRed, Band(i * 2, i * 2 + 1));
                dl.FillRect(x, y, 5, 4, Palette.FlagBlue);
                break;
        }
    }

    /// <summary>Turf fixed to the world, so it scrolls with the camera.</summary>
    public static void DrawGrass(DrawList dl, double top, double h, double cameraX) => DrawTurf(dl, top, h, cameraX);

    /// <summary>
    /// A running strip as in the 1983 arcade: turf at the top with the distance painted on it in white, and two
    /// lanes of speckled tartan between white lines below; blocks, start and finish.
    /// </summary>
    public static void DrawLaneStrip(DrawList dl, double top, double cameraX, int laneNumber, double finishM, string laneLabel, Rgba labelColor)
    {
        double h = Layout.StripHeight;
        dl.PushClip(0, top, Screen.Width, h);
        const double turfH = 13;
        DrawTurf(dl, top, turfH, cameraX);
        double trackTop = top + turfH, trackH = h - turfH;
        FillTartan(dl, 0, trackTop, Screen.Width, trackH, cameraX);
        double ground = Layout.StripGround(top);
        double[] lines = [trackTop, trackTop + 11, ground + 2.2];
        foreach (double ly in lines) dl.FillRect(0, ly, Screen.Width, 1, Palette.LaneLine);

        // distance painted on the turf every 10 m, with a tick on the first line
        double firstTick = Math.Floor(cameraX / 10) * 10;
        for (double m = firstTick; m <= cameraX + Screen.Width / Layout.PxPerMeterX + 10; m += 10)
        {
            double sx = Layout.ToScreenX(m, cameraX);
            if (sx < -24 || sx > Screen.Width + 4) continue;
            dl.FillRect(sx, trackTop - 2, 1, 3, Palette.LaneLine);
            if (m > 0 && m < finishM) PixelFont.Draw(dl, sx + 3, top + 3.5, ((int)m).ToString(), Palette.LaneLine, 1);
        }
        // start line, blocks, lane number and the runner's label
        double startX = Layout.ToScreenX(0, cameraX);
        if (startX > -40 && startX < Screen.Width)
        {
            dl.FillRect(startX - 1, trackTop, 2, trackH, Palette.LaneLine);
            // starting blocks behind the line
            dl.FillRect(startX - 7, ground - 0.6, 6, 1, Palette.DarkGrey);
            dl.FillPolygon(Palette.Kerb, new Vec2(startX - 6.5, ground - 0.6), new Vec2(startX - 4.5, ground - 0.6), new Vec2(startX - 4.5, ground - 2.6));
            dl.FillPolygon(Palette.Kerb, new Vec2(startX - 3.5, ground - 0.6), new Vec2(startX - 1.5, ground - 0.6), new Vec2(startX - 1.5, ground - 2.2));
            PixelFont.Draw(dl, startX - 11, trackTop + 2.5, laneNumber.ToString(), Palette.LaneLine, 1, TextAlign.Center);
            PixelFont.Draw(dl, startX + 14, top + 3.5, laneLabel, Palette.White, 1);
        }
        // finish line with its red and white post on the turf
        double fx = Layout.ToScreenX(finishM, cameraX);
        if (fx > -10 && fx < Screen.Width + 10)
        {
            dl.FillRect(fx - 1, trackTop, 2, trackH, Palette.LaneLine);
            dl.FillRect(fx - 0.6, top + 3, 1.2, turfH - 3, Palette.White);
            dl.FillRect(fx + 0.6, top + 3, 7, 3, Palette.SignalRed);
        }
        dl.PopClip();
    }

    public static void DrawHurdle(DrawList dl, double sx, double groundY, double fallAnim)
    {
        // A hurdle: two uprights, a top bar with blue stripe. When knocked, it tilts forward.
        // 1.07 m tall against a 1.8 m athlete: about 14 px when the sprite is 24 px.
        const double h = 14;
        double tilt = fallAnim * 80;
        var baseL = new Vec2(sx - 1.5, groundY);
        Vec2 Rot(Vec2 p) => baseL + (p - baseL).Rotate(tilt);
        var tl = Rot(new Vec2(sx - 1.5, groundY - h));
        var tr = Rot(new Vec2(sx + 1.5, groundY - h));
        var bl = baseL;
        var br = Rot(new Vec2(sx + 1.5, groundY));
        dl.Line(bl, tl, 1, Palette.Hurdle);
        dl.Line(br, tr, 1, Palette.Hurdle);
        dl.Line(Rot(new Vec2(sx - 1.5, groundY - h * 0.45)), Rot(new Vec2(sx + 1.5, groundY - h * 0.45)), 0.8, Palette.Hurdle);
        var barL = Rot(new Vec2(sx - 2.4, groundY - h));
        var barR = Rot(new Vec2(sx + 2.4, groundY - h));
        dl.Line(barL, barR, 2.4, Palette.HurdleBar);
        dl.Line(Rot(new Vec2(sx - 2.4, groundY - h + 0.7)), Rot(new Vec2(sx + 2.4, groundY - h + 0.7)), 0.9, Palette.HurdleStripe);
        dl.FillRect(sx - 3.5, groundY - 0.5, 7, 1, Palette.Hurdle);
    }

    /// <summary>Long-jump field: far track, runway, slanted board and the grey sand pit of the arcade.</summary>
    public static void DrawLongJumpField(DrawList dl, double cameraX, double boardM, double landingMark) =>
        DrawJumpField(dl, cameraX, boardM, Rules.LongJumpPitStart, 11.0, 2, landingMark);

    /// <summary>Triple-jump runway: the same field, with the pit much farther from the board.</summary>
    public static void DrawTripleJumpField(DrawList dl, double cameraX, double boardM, double pitStartM, IReadOnlyList<double?> landings)
    {
        DrawJumpField(dl, cameraX, boardM, pitStartM, pitStartM + 10.0, (int)Math.Round(pitStartM), landings[2] is double m ? m - boardM : 0);
        double top = Layout.FieldTop, h = Layout.FieldBottom - Layout.FieldTop;
        dl.PushClip(0, top, Screen.Width, h);
        // hop and step touch-downs: dark foot marks on the runway
        for (int i = 0; i < 2; i++)
        {
            if (landings[i] is not double x) continue;
            double sx = Layout.ToScreenX(x, cameraX);
            if (sx < -4 || sx > Screen.Width + 4) continue;
            dl.FillRect(sx - 2, top + JumpGround - 0.5, 4, 1.5, Palette.Black);
        }
        dl.PopClip();
    }

    /// <summary>Feet line of the jump runway below the top of the field, and how far the oblique view shifts x per pixel down.</summary>
    private const double JumpGround = 58, JumpSlant = 0.6;

    private static void DrawJumpField(DrawList dl, double cameraX, double boardM, double pitStartM, double pitEndM, int firstMarker, double landingMark)
    {
        double top = Layout.FieldTop, h = Layout.FieldBottom - Layout.FieldTop;
        dl.PushClip(0, top, Screen.Width, h);
        DrawTurf(dl, top, h, cameraX);
        DrawFarTrack(dl, top, cameraX);
        double ground = top + JumpGround;
        double runTop = ground - 9, runH = 18;
        double pitTop = runTop - 9, pitBottom = runTop + runH + 7;
        // the view is oblique: anything nearer the camera (lower on screen) is drawn further right
        double Skew(double sx, double y) => sx + (y - ground) * JumpSlant;
        double boardX = Layout.ToScreenX(boardM, cameraX);
        double pitL = Layout.ToScreenX(boardM + pitStartM, cameraX);
        double pitR = Layout.ToScreenX(boardM + pitEndM, cameraX);
        // runway up to the board (and on to the pit when the pit is farther away, as in the triple jump)
        double runEnd = Math.Max(boardX + 8, pitL + 8);
        FillTartan(dl, 0, runTop, Math.Max(0, runEnd), runH, cameraX);
        dl.FillRect(0, runTop, Math.Max(0, runEnd), 1, Palette.LaneLine);
        dl.FillRect(0, runTop + runH - 1, Math.Max(0, runEnd), 1, Palette.LaneLine);
        // the take-off board: a slanted white line across the runway
        dl.Line(Skew(boardX, runTop + 1), runTop + 1, Skew(boardX, runTop + runH - 1), runTop + runH - 1, 1.8, Palette.Board);
        // sand pit: a grey parallelogram with a white kerb
        dl.FillPolygon(Palette.White,
            new Vec2(Skew(pitL, pitTop) - 2, pitTop - 1.5), new Vec2(Skew(pitR, pitTop) + 2, pitTop - 1.5),
            new Vec2(Skew(pitR, pitBottom) + 2, pitBottom + 1.5), new Vec2(Skew(pitL, pitBottom) - 2, pitBottom + 1.5));
        dl.FillPolygon(Palette.Sand,
            new Vec2(Skew(pitL, pitTop), pitTop), new Vec2(Skew(pitR, pitTop), pitTop),
            new Vec2(Skew(pitR, pitBottom), pitBottom), new Vec2(Skew(pitL, pitBottom), pitBottom));
        if (pitR > -30 && pitL < Screen.Width + 30)
        {
            for (int i = 0; i < 70; i++)
            {
                uint hsh = Hash(i, 91);
                double gy = pitTop + 1.5 + ((hsh >> 10) % 1000) / 1000.0 * (pitBottom - pitTop - 3);
                double gx = Skew(pitL, gy) + 2 + (hsh % 1000) / 1000.0 * (pitR - pitL - 4);
                dl.FillRect(gx, gy, 1, 1, (hsh >> 20) % 3 == 0 ? Palette.SandLight : Palette.SandEdge);
            }
        }
        // metre board on its legs behind the pit: numbers over pink ticks
        double boardY = pitTop - 11;
        double mbL = Skew(pitL, boardY) - 4, mbR = Skew(pitR, boardY) + 4;
        dl.FillRect(mbL, boardY, mbR - mbL, 6.5, Palette.White);
        for (int m = firstMarker; m <= (int)Math.Round(pitEndM); m++)
        {
            double sx = Skew(Layout.ToScreenX(boardM + m, cameraX), boardY);
            if (sx < -8 || sx > Screen.Width + 8) continue;
            PixelFont.Draw(dl, sx, boardY + 0.8, m.ToString(), Palette.Black, 0.55, TextAlign.Center);
            dl.FillRect(sx - 0.4, boardY + 5, 0.8, 1.5, Palette.HudPink);
            if (m % 2 == 0) dl.FillRect(sx + 9, boardY + 6.5, 3, 2.5, Palette.White);
        }
        // the small electronic board behind the runway
        double ebX = Skew(boardX, top + 8) + 8;
        dl.FillRect(ebX, top + 7, 46, 15, Palette.HudCyan);
        dl.FillRect(ebX + 1.5, top + 8.5, 43, 12, Palette.Black);
        if (landingMark > 0)
        {
            // the two footprints and the measuring line where the jumper landed
            double sx = Layout.ToScreenX(boardM + landingMark, cameraX);
            dl.FillRect(sx - 2, ground - 1.5, 2.4, 1.4, Palette.DarkGrey);
            dl.FillRect(sx + 0.8, ground + 0.6, 2.4, 1.4, Palette.DarkGrey);
            dl.Line(Skew(sx, pitTop + 2), pitTop + 2, Skew(sx, pitBottom - 2), pitBottom - 2, 1.2, Palette.HudRed);
        }
        dl.PopClip();
    }

    /// <summary>Distance arcs across a throwing sector, centred on the measuring point.</summary>
    private static void DrawSectorArcs(DrawList dl, double originX, double originY, double originM, double cameraX, double top, double h)
    {
        for (int m = 10; m <= 110; m += 10)
        {
            double sx = Layout.ToScreenX(originM + m, cameraX);
            if (sx < -10 || sx > Screen.Width + 10) continue;
            double r = sx - originX;
            if (r > 2) dl.Polyline(0.8, Palette.White, ArcPoints(originX, originY, r, -24, 24));
            else dl.FillRect(sx, top + 6, 0.8, h - 12, Palette.White);
            PixelFont.Draw(dl, sx + 2, top + 3, m.ToString(), Palette.White, 0.75);
        }
    }

    /// <summary>Javelin field: the far track, the tartan runway with its foul arc and the landing sector with 10 m arcs.</summary>
    public static void DrawJavelinField(DrawList dl, double cameraX, double lineM)
    {
        double top = Layout.FieldTop, h = Layout.FieldBottom - Layout.FieldTop;
        dl.PushClip(0, top, Screen.Width, h);
        DrawTurf(dl, top, h, cameraX);
        DrawFarTrack(dl, top, cameraX);
        double runTop = top + 50, runH = 20;
        double lineX = Layout.ToScreenX(lineM, cameraX);
        FillTartan(dl, 0, runTop, Math.Max(0, lineX), runH, cameraX);
        dl.FillRect(0, runTop, Math.Max(0, lineX), 1, Palette.LaneLine);
        dl.FillRect(0, runTop + runH - 1, Math.Max(0, lineX), 1, Palette.LaneLine);
        // foul arc at the end of the runway
        double cy = runTop + runH / 2;
        dl.Polyline(1.6, Palette.White, ArcPoints(lineX - 56, cy, 58, -10, 10, 8));
        // sector lines and arcs, on the turf below the far track
        dl.PushClip(0, top + FarTrackBottom, Screen.Width, h - FarTrackBottom);
        double sectorStart = lineX + 3;
        dl.Line(sectorStart, cy, sectorStart + 300, cy - 75, 0.8, Palette.White);
        dl.Line(sectorStart, cy, sectorStart + 300, cy + 75, 0.8, Palette.White);
        DrawSectorArcs(dl, lineX, cy, lineM, cameraX, top + FarTrackBottom, h - FarTrackBottom);
        dl.PopClip();
        dl.PopClip();
    }

    /// <summary>Hammer field: the far track, the circle inside its cage on the left and the landing sector to the right.</summary>
    public static void DrawHammerField(DrawList dl, double cameraX)
    {
        double top = Layout.FieldTop, h = Layout.FieldBottom - Layout.FieldTop;
        dl.PushClip(0, top, Screen.Width, h);
        DrawTurf(dl, top, h, cameraX);
        DrawFarTrack(dl, top, cameraX);
        double cx = Layout.ToScreenX(0, cameraX);
        double cy = top + 60;
        // sector, on the turf below the far track
        dl.PushClip(0, top + FarTrackBottom, Screen.Width, h - FarTrackBottom);
        dl.Line(cx + 14, cy, Screen.Width + 400, top - 40, 0.8, Palette.White);
        dl.Line(cx + 14, cy, Screen.Width + 400, top + h + 40, 0.8, Palette.White);
        DrawSectorArcs(dl, cx, cy, 0, cameraX, top + FarTrackBottom, h - FarTrackBottom);
        dl.PopClip();
        // throwing circle: a tartan disc with a white rim
        dl.FillEllipse(cx, cy, 16, 9, Palette.White);
        dl.FillEllipse(cx, cy, 14.5, 7.8, Palette.Track);
        dl.FillRect(cx - 14, cy - 0.3, 28, 0.6, Palette.TrackDark);
        // cage: posts, three rails and the top ring
        var cage = new List<Vec2>();
        for (int i = 0; i <= 10; i++)
        {
            double a = Math.PI * 0.55 + i / 10.0 * Math.PI * 0.9;
            cage.Add(new Vec2(cx + Math.Cos(a) * 24, cy + Math.Sin(a) * 15));
        }
        for (int k = 1; k < 4; k++)
        {
            var row = new Vec2[cage.Count];
            for (int i = 0; i < cage.Count; i++) row[i] = new Vec2(cage[i].X, cage[i].Y - k * 3.5);
            dl.Polyline(0.4, Palette.Cage, row);
        }
        dl.Polyline(1.2, Palette.Cage, cage.ToArray());
        for (int i = 0; i <= 10; i += 2)
        {
            var p = cage[i];
            dl.Line(p.X, p.Y, p.X, p.Y - 14, 1, Palette.Cage);
        }
        var topRing = new Vec2[cage.Count];
        for (int i = 0; i < cage.Count; i++) topRing[i] = new Vec2(cage[i].X, cage[i].Y - 14);
        dl.Polyline(1, Palette.Cage, topRing);
        dl.PopClip();
    }

    /// <summary>Pixels a jumper standing on the high-jump mat is drawn above the ground line (false perspective).</summary>
    public const double HighJumpMatLift = 9;

    /// <summary>
    /// High-jump apron with the painted take-off zone, both uprights, the bar and the landing mat.
    /// The bar plane is at world x = 0; the mat is drawn to the right of it in false perspective.
    /// </summary>
    public static void DrawHighJumpField(DrawList dl, double cameraX, double barHeightM, double barFallAnim, double groundY)
    {
        double top = Layout.FieldTop, h = Layout.FieldBottom - Layout.FieldTop;
        dl.PushClip(0, top, Screen.Width, h);
        DrawTurf(dl, top, h, cameraX);
        DrawFarTrack(dl, top, cameraX);
        double barX = Layout.ToScreenX(0, cameraX);
        const double apronTop = -12, apronH = 26;

        // apron: the wide tartan fan in front of the bar, running under the mat
        double apronW = Math.Max(0, barX + 58);
        FillTartan(dl, 0, groundY + apronTop, apronW, apronH, cameraX);
        dl.FillRect(0, groundY + apronTop, apronW, 0.8, Palette.LaneLine);
        dl.FillRect(0, groundY + apronTop + apronH - 0.8, apronW, 0.8, Palette.LaneLine);
        for (double m = Math.Floor(cameraX / 2) * 2; m < 0; m += 2)
        {
            double sx = Layout.ToScreenX(m, cameraX);
            if (sx < -2 || sx > Screen.Width) continue;
            dl.FillRect(sx, groundY + apronTop + 1, 0.8, 3, Palette.LaneLine);
        }

        // take-off zone: a pale band with the best spot as a white line
        double zoneL = Layout.ToScreenX(Rules.HighJumpZoneFar, cameraX);
        double zoneR = Layout.ToScreenX(Rules.HighJumpZoneNear, cameraX);
        double bestX = Layout.ToScreenX(Rules.HighJumpZoneBest, cameraX);
        dl.FillRect(zoneL, groundY + apronTop + 0.8, zoneR - zoneL, apronH - 1.6, Palette.TakeoffZone);
        dl.FillRect(zoneL, groundY + apronTop + 0.8, 0.8, apronH - 1.6, Palette.LaneLine);
        dl.FillRect(zoneR - 0.8, groundY + apronTop + 0.8, 0.8, apronH - 1.6, Palette.LaneLine);
        dl.FillRect(bestX - 0.7, groundY + apronTop + 0.8, 1.4, apronH - 1.6, Palette.White);

        // mat: a padded box seen from the side, the top face lighter than the front, with the cushion seams
        var matFront = new[]
        {
            new Vec2(barX - 3, groundY - 4), new Vec2(barX + 48, groundY - 4),
            new Vec2(barX + 50, groundY + 8), new Vec2(barX - 3, groundY + 8),
        };
        dl.FillPolygon(Palette.MatDark, matFront);
        var matTop = new[]
        {
            new Vec2(barX + 1, groundY - 14), new Vec2(barX + 46, groundY - 14),
            new Vec2(barX + 48, groundY - 4), new Vec2(barX - 3, groundY - 4),
        };
        dl.FillPolygon(Palette.Mat, matTop);
        for (int k = 1; k < 4; k++)
        {
            double sx = barX - 3 + k * 12.5;
            dl.Line(sx + 1, groundY - 14, sx, groundY + 8, 0.5, Palette.MatDark.Darker(0.8));
        }
        dl.Line(barX - 3, groundY - 4, barX + 48, groundY - 4, 0.6, Palette.MatDark.Darker(0.7));

        // uprights on both sides of the mat (the far one slightly shorter for depth), with base plates
        double barPx = barHeightM * Layout.PxPerMeterY;
        double postTop = groundY - barPx - 12;
        dl.FillRect(barX - 3, groundY - 1, 5.6, 1.4, Palette.UprightBase);
        dl.FillRect(barX - 1.2, postTop, 2, groundY - postTop, Palette.Upright);
        dl.FillRect(barX + 44.4, postTop + 2, 1.6, groundY - 14 - (postTop + 2), Palette.Upright.Darker(0.8));
        // height ticks on the near upright every 10 cm around the bar
        for (int i = -2; i <= 2; i++)
        {
            double ty = groundY - (barHeightM + i * 0.1) * Layout.PxPerMeterY;
            dl.FillRect(barX + 0.8, ty, i == 0 ? 2.2 : 1.2, 0.6, Palette.Black);
        }

        // bar
        double barY = groundY - barPx;
        if (barFallAnim <= 0)
        {
            dl.FillRect(barX - 1, barY - 0.7, 46, 1.4, Palette.Bar);
            dl.FillRect(barX + 9, barY - 0.7, 6, 1.4, Palette.FlagRed);
            dl.FillRect(barX + 27, barY - 0.7, 6, 1.4, Palette.FlagRed);
            dl.FillRect(barX + 43.4, barY - 1.9, 1.4, 3.6, Palette.LightGrey);
        }
        else
        {
            // knocked off: the near end drops first, both ends settle on the mat
            double g = barFallAnim * barFallAnim;
            double nearDrop = Math.Min(1, barFallAnim * 1.6);
            double matNear = groundY - 11, matFar = groundY - 13;
            var a = new Vec2(barX + 3 + nearDrop * 4, barY + (matNear - barY) * nearDrop * nearDrop);
            var b = new Vec2(barX + 43 - g * 2, barY + (matFar - barY) * g);
            dl.Line(a, b, 1.4, Palette.Bar);
            var mid = (a + b) * 0.5;
            dl.FillCircle(mid.X, mid.Y, 1.1, Palette.FlagRed);
        }

        // height label beside the far upright, out of the jumper's way
        PixelFont.Draw(dl, barX + 48, postTop + 1, FormatMeters(barHeightM), Palette.White, 0.5, TextAlign.Left);
        dl.PopClip();
    }

    // ------------------------------------------------------------------ Hyper Sports

    /// <summary>A swimming lane: deck, blue water with drifting ripples, lane ropes, start block and touch pad.</summary>
    public static void DrawPoolStrip(DrawList dl, double top, double cameraX, int laneNumber, double finishM, string laneLabel, Rgba labelColor, double time)
    {
        double h = Layout.StripHeight;
        double camPx = cameraX * Layout.PxPerMeterX;
        dl.PushClip(0, top, Screen.Width, h);
        dl.FillRect(0, top, Screen.Width, h, Palette.PoolDeck);
        double waterTop = top + 8, waterH = 28;
        dl.FillRect(0, waterTop, Screen.Width, waterH, Palette.Water);
        // ripples drifting with the camera
        for (int row = 0; row < 4; row++)
        {
            double y = waterTop + 4 + row * 6.5;
            int first = (int)Math.Floor(camPx / 16) - 1;
            for (int k = first; k <= first + Screen.Width / 16 + 2; k++)
            {
                double x = k * 16 - camPx + (row % 2) * 8;
                double wobble = Math.Sin(time * 3 + row + k) * 0.8;
                dl.FillRect(x, y + wobble, 6, 0.9, Palette.WaterLight);
            }
        }
        // lane ropes: alternating floats
        int firstFloat = (int)Math.Floor(camPx / 6) - 1;
        for (int k = firstFloat; k <= firstFloat + Screen.Width / 6 + 2; k++)
        {
            double x = k * 6 - camPx;
            var c = k % 2 == 0 ? Palette.LaneRope : Palette.HudRed;
            dl.FillRect(x, waterTop - 0.6, 4, 1.6, c);
            dl.FillRect(x, waterTop + waterH - 1, 4, 1.6, c);
        }
        // distance marks every 10 m on the pool floor
        for (double m = Math.Floor(cameraX / 10) * 10; m <= cameraX + Screen.Width / Layout.PxPerMeterX + 10; m += 10)
        {
            double sx = Layout.ToScreenX(m, cameraX);
            if (sx < -4 || sx > Screen.Width + 4) continue;
            dl.FillRect(sx, waterTop + 2, 1, waterH - 4, Palette.WaterDark);
            if (m > 0 && m < finishM) PixelFont.Draw(dl, sx + 2, waterTop + waterH - 6, ((int)m).ToString(), Palette.WaterLight, 0.5);
        }
        // start wall with the block and the lane number; the deck runs from the wall to the edge of the screen
        double startX = Layout.ToScreenX(0, cameraX);
        if (startX > 0 && startX < Screen.Width)
        {
            dl.FillRect(0, top, startX, h, Palette.PoolDeck.Darker(0.85));
            dl.FillRect(startX - 1, waterTop, 1.5, waterH, Palette.White);
            dl.FillRect(startX - 7, waterTop - 6, 7, 6, Palette.White);
            dl.FillRect(startX - 16, waterTop + waterH / 2 - 5, 10, 10, Palette.White);
            PixelFont.Draw(dl, startX - 11, waterTop + waterH / 2 - 3.5, laneNumber.ToString(), Palette.Black, 1, TextAlign.Center);
            PixelFont.Draw(dl, startX + 14, top + 1.5, laneLabel, labelColor, 1);
        }
        // finish wall and the yellow touch pad; past the wall there is only deck
        double fx = Layout.ToScreenX(finishM, cameraX);
        if (fx > -10 && fx < Screen.Width + 10)
        {
            dl.FillRect(fx, top, Math.Max(0, Screen.Width - fx), h, Palette.PoolDeck.Darker(0.85));
            dl.FillRect(fx - 1.5, waterTop, 2, waterH, Palette.HudYellow);
            dl.FillRect(fx - 2, waterTop - 6, 1.2, 6, Palette.White);
            dl.FillRect(fx - 2, waterTop - 6, 7, 3, Palette.FlagRed);
        }
        dl.PopClip();
    }

    /// <summary>
    /// The skeet field of the 1984 arcade: open turf dotted with dark pixels and bushes, the grey shooting pad,
    /// the two trap houses at the edges and the two fixed sights the clays fly through.
    /// </summary>
    public static void DrawSkeetRange(DrawList dl, double groundY, bool leftHot, bool rightHot, double sightRadius = Rules.SkeetHitRadius)
    {
        double top = Layout.FieldTop, h = Layout.FieldBottom - Layout.FieldTop;
        dl.PushClip(0, top, Screen.Width, h);
        dl.FillRect(0, top, Screen.Width, h, Palette.Grass);
        Speckle(dl, 0, top, Screen.Width, h, 0, Palette.Black, 10, 6);
        // bushes
        for (int i = 0; i < 6; i++)
        {
            uint hsh = Hash(i, 33);
            double bx = 10 + hsh % 236, by = top + 8 + (hsh >> 9) % 60;
            dl.FillEllipse(bx, by, 3.5, 2.5, Palette.GrassDark);
            dl.FillRect(bx - 1, by - 1, 1, 1, Palette.Black);
            dl.FillRect(bx + 1, by + 0.5, 1, 1, Palette.Black);
        }
        // shooting pad: a pale concrete fan under the shooter
        dl.FillEllipse(Screen.Width / 2, groundY + 3, 22, 6, Palette.Kerb);
        dl.FillEllipse(Screen.Width / 2, groundY + 3, 19.5, 4.8, Palette.Khaki);
        // low house on the left, high house on the right
        DrawTrapHouse(dl, Rules.SkeetLeftHouse * Layout.PxPerMeterX, groundY, 11, Rules.SkeetLaunchHeight * Layout.SkeetPxPerMeterY, faceRight: true);
        DrawTrapHouse(dl, Rules.SkeetRightHouse * Layout.PxPerMeterX, groundY, 11, Rules.SkeetLaunchHeight * Layout.SkeetPxPerMeterY + 8, faceRight: false);
        // sights
        DrawSight(dl, Rules.SkeetLeftSight * Layout.PxPerMeterX, groundY - Rules.SkeetSightHeight * Layout.SkeetPxPerMeterY, leftHot, sightRadius);
        DrawSight(dl, Rules.SkeetRightSight * Layout.PxPerMeterX, groundY - Rules.SkeetSightHeight * Layout.SkeetPxPerMeterY, rightHot, sightRadius);
        dl.PopClip();
    }

    private static void DrawTrapHouse(DrawList dl, double cx, double groundY, double w, double h, bool faceRight)
    {
        // a grey concrete block with a slanted roof, the opening towards the field
        double l = cx - w / 2, r = cx + w / 2;
        dl.FillRect(l, groundY - h, w, h, Palette.Kerb);
        dl.FillPolygon(Palette.Khaki, new Vec2(l, groundY - h), new Vec2(r, groundY - h),
            new Vec2(faceRight ? r : r - 3, groundY - h - 3), new Vec2(faceRight ? l + 3 : l, groundY - h - 3));
        double doorX = faceRight ? r - 2 : l;
        dl.FillRect(doorX, groundY - h + 2, 2, 3, Palette.Black);
    }

    /// <summary>A square sight as big as its hit zone, red like the arcade's: it grows with the shooter's streak and turns yellow on a clay.</summary>
    private static void DrawSight(DrawList dl, double cx, double cy, bool hot, double radiusM)
    {
        double r = radiusM * Layout.SkeetPxPerMeterY;
        var color = hot ? Palette.Lime : Palette.SignalRed;
        double t = hot ? 1.6 : 1, arm = r * 0.7;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                double x = cx + sx * r, y = cy + sy * r;
                dl.FillRect(sx < 0 ? x : x - arm, sy < 0 ? y : y - t, arm, t, color);
                dl.FillRect(sx < 0 ? x : x - t, sy < 0 ? y : y - arm, t, arm, color);
            }
        }
    }

    /// <summary>A clay target in flight (golden ones pay a bonus).</summary>
    public static void DrawClay(DrawList dl, double sx, double sy, bool golden)
    {
        dl.FillEllipse(sx, sy + 0.6, 3.4, 1.4, golden ? Palette.ClayGold.Darker(0.7) : Palette.ClayDark);
        dl.FillEllipse(sx, sy, 3.2, 1.5, golden ? Palette.ClayGold : Palette.Clay);
    }

    /// <summary>The bonus bird of a perfect skeet round: a flat white bird flapping across the range.</summary>
    public static void DrawBonusBird(DrawList dl, double sx, double sy, int dir, double time)
    {
        bool up = (int)(time * 8) % 2 == 0;
        dl.FillEllipse(sx, sy, 3.6, 1.8, Palette.White);
        dl.FillRect(sx + dir * 3, sy - 1.6, 2, 2, Palette.White);          // head
        dl.FillRect(sx + dir * 5, sy - 0.8, 1.5, 0.8, Palette.HudYellow);  // beak
        dl.FillRect(sx - 1.5, up ? sy - 4.5 : sy + 0.5, 3, 4, Palette.LightGrey); // wing
    }

    /// <summary>
    /// The gymnastics hall of the 1984 arcade: tartan floor, the teal carpet, the white springboard and horse, the
    /// dotted landing mat, and the monitor and the judges' desk at the back. World x in metres from the start.
    /// </summary>
    public static void DrawVaultField(DrawList dl, double cameraX, double boardM, double horseStartM, double horseEndM, double horseHeightM, double groundY)
    {
        double top = Layout.FieldTop, h = Layout.FieldBottom - Layout.FieldTop;
        dl.PushClip(0, top, Screen.Width, h);
        FillTartan(dl, 0, top, Screen.Width, h, cameraX);
        dl.FillRect(0, top + 4, Screen.Width, 1, Palette.LaneLine);
        double boardX = Layout.ToScreenX(boardM, cameraX);
        double hs = Layout.ToScreenX(horseStartM, cameraX);
        double he = Layout.ToScreenX(horseEndM, cameraX);
        // monitor and judges' desk behind the landing area
        double mx = he + 26;
        dl.FillRect(mx + 7, top + 24, 4, 4, Palette.Kerb);
        dl.FillRect(mx, top + 10, 18, 14, Palette.Khaki);
        dl.FillRect(mx + 1.5, top + 11.5, 15, 11, Palette.Black);
        double jx = mx + 30;
        for (int i = 0; i < 3; i++)
        {
            dl.FillRect(jx + 6 + i * 9, top + 9, 3, 2, Palette.Black);
            dl.FillRect(jx + 6 + i * 9, top + 11, 3, 2, Palette.Skin);
            dl.FillRect(jx + 5 + i * 9, top + 13, 5, 3, i == 1 ? Palette.SignalRed : Palette.DeepBlue);
        }
        dl.FillPolygon(Palette.Kerb, new Vec2(jx, top + 16), new Vec2(jx + 40, top + 16), new Vec2(jx + 44, top + 30), new Vec2(jx + 4, top + 30));
        dl.FillRect(jx, top + 15, 40, 9, Palette.Cream);
        dl.FillRect(jx + 8, top + 17, 26, 5, Palette.Lime);
        dl.FillRect(jx + 9, top + 18, 24, 3, Palette.Black);
        // the carpet: a teal strip under the whole run, with a tick every 5 m
        dl.FillRect(0, groundY - 4, Screen.Width, 10, Palette.Teal);
        for (double m = Math.Floor(cameraX / 5) * 5; m < boardM; m += 5)
        {
            double sx = Layout.ToScreenX(m, cameraX);
            if (sx < -2 || sx > Screen.Width) continue;
            dl.FillRect(sx, groundY - 4, 0.8, 3, Palette.LaneLine);
        }
        // springboard: a white wedge rising towards the horse
        double boardLen = Rules.VaultBoardZone * Layout.PxPerMeterX;
        dl.FillPolygon(Palette.Black, new Vec2(boardX - boardLen, groundY + 2), new Vec2(boardX + 4, groundY + 2), new Vec2(boardX + 4, groundY + 0.5), new Vec2(boardX - boardLen, groundY + 0.5));
        dl.FillPolygon(Palette.Cream, new Vec2(boardX - boardLen, groundY + 1), new Vec2(boardX + 4, groundY + 1), new Vec2(boardX + 4, groundY - 5), new Vec2(boardX - boardLen + 4, groundY - 1));
        dl.FillRect(boardX - 2, groundY - 4, 1, 4, Palette.HudRed);
        // landing mat: a pale dotted parallelogram lying on the carpet
        double matL = he + 4, matR = he + 124;
        dl.FillPolygon(Palette.Kerb, new Vec2(matL - 4, groundY - 5), new Vec2(matR - 4, groundY - 5), new Vec2(matR + 5, groundY + 8), new Vec2(matL + 5, groundY + 8));
        dl.FillPolygon(Palette.Cream, new Vec2(matL - 3, groundY - 4), new Vec2(matR - 5, groundY - 4), new Vec2(matR + 3, groundY + 6), new Vec2(matL + 5, groundY + 6));
        for (int row = 0; row < 4; row++)
        {
            double y = groundY - 3 + row * 2.4;
            for (double x = Math.Max(matL + row * 2, -3 + (row & 1) * 2); x < Math.Min(matR - 4 + row * 2, Screen.Width); x += 4)
                dl.FillRect(x, y, 1, 1, Palette.Kerb);
        }
        // the horse: a white padded body on two grey legs
        double horseTop = groundY - horseHeightM * Layout.PxPerMeterY;
        dl.FillRect(hs + 4, horseTop + 4, 3, groundY - horseTop - 4, Palette.Kerb);
        dl.FillRect(he - 7, horseTop + 4, 3, groundY - horseTop - 4, Palette.Kerb);
        dl.FillRect(hs + 1, groundY - 1.5, he - hs - 2, 1.5, Palette.Kerb);
        dl.FillRect(hs, horseTop, he - hs, 8, Palette.Khaki);
        dl.FillEllipse(hs, horseTop + 4, 3, 4, Palette.Khaki);
        dl.FillEllipse(he, horseTop + 4, 3, 4, Palette.Khaki);
        dl.FillRect(hs - 1, horseTop, he - hs + 2, 5, Palette.Cream);
        dl.PopClip();
    }

    /// <summary>
    /// The archery range of the 1984 arcade: plain turf, the white shooting line on the left and the black rail
    /// the target slides along on the right, with the target face on its wooden board.
    /// </summary>
    public static void DrawArcheryRange(DrawList dl, double shooterX, double targetX, double targetCy, double groundY)
    {
        double top = Layout.FieldTop, h = Layout.FieldBottom - Layout.FieldTop;
        dl.PushClip(0, top, Screen.Width, h);
        dl.FillRect(0, top, Screen.Width, h, Palette.Grass);
        dl.FillRect(ArcheryLineX, top, 1, h, Palette.Cream);
        dl.FillRect(targetX - 3, top, 8, h, Palette.Black);
        // face on its board: ten rings, two per colour
        double r = Rules.ArcheryTargetRadius * Layout.ArcheryPxPerMeter;
        double ring = Rules.ArcheryRing * Layout.ArcheryPxPerMeter;
        dl.FillRect(targetX - r - 3, targetCy - r - 3, 2 * r + 6, 2 * r + 6, Palette.TargetStand);
        dl.FillCircle(targetX, targetCy, r, Palette.TargetWhite);
        dl.FillCircle(targetX, targetCy, ring * 8, Palette.TargetBlack);
        dl.FillCircle(targetX, targetCy, ring * 6, Palette.TargetBlue);
        dl.FillCircle(targetX, targetCy, ring * 4, Palette.TargetRed);
        dl.FillCircle(targetX, targetCy, ring * 2, Palette.TargetGold);
        dl.FillCircle(targetX, targetCy, 0.6, Palette.Black);
        dl.PopClip();
    }

    /// <summary>An arrow: shaft, point and red fletching. <paramref name="angleDeg"/> is the screen angle (0 = right, positive = down).</summary>
    public static void DrawArrow(DrawList dl, double tipX, double tipY, double angleDeg, double length)
    {
        var dir = Vec2.FromAngle(angleDeg);
        var tip = new Vec2(tipX, tipY);
        var tail = tip - dir * length;
        dl.Line(tail, tip, 0.9, Palette.Arrow);
        dl.Line(tip - dir * 1.6, tip, 1.4, Palette.Grey);
        var side = new Vec2(-dir.Y, dir.X);
        dl.FillPolygon(Palette.Fletching, tail, tail + dir * 2.4 + side * 1.4, tail + dir * 2.4 - side * 1.4);
    }

    /// <summary>
    /// The weightlifting stage of the 1984 arcade: tartan floor, a green platform on a blue striped podium with
    /// its name plate, and the judges' tower with three lights.
    /// </summary>
    public static void DrawLiftingPlatform(DrawList dl, double groundY, int lights)
    {
        double top = Layout.FieldTop, h = Layout.FieldBottom - Layout.FieldTop;
        dl.PushClip(0, top, Screen.Width, h);
        FillTartan(dl, 0, top, Screen.Width, h, 0);
        const double cx = Screen.Width / 2, half = 84;
        double platTop = groundY - 9, platFront = groundY + 4;
        // podium front: blue and aqua stripes, with the black name plate framed in yellow
        dl.FillRect(cx - half, platFront, 2 * half, Layout.FieldBottom - platFront, Palette.DeepBlue);
        for (double x = cx - half; x < cx + half; x += 4) dl.FillRect(x, platFront, 2, Layout.FieldBottom - platFront, Palette.AquaDark);
        dl.FillRect(cx - half + 6, platFront + 2, 2 * half - 12, Layout.FieldBottom - platFront - 4, Palette.Lime);
        dl.FillRect(cx - half + 7.5, platFront + 3.5, 2 * half - 15, Layout.FieldBottom - platFront - 7, Palette.Black);
        // platform top: speckled green, narrower at the back
        dl.FillPolygon(Palette.Grass, new Vec2(cx - half + 10, platTop), new Vec2(cx + half - 10, platTop), new Vec2(cx + half, platFront), new Vec2(cx - half, platFront));
        Speckle(dl, cx - half + 10, platTop, 2 * half - 20, platFront - platTop, 0, Palette.GrassDark, 6, 3);
        dl.FillRect(cx - half, platFront - 0.6, 2 * half, 1.2, Palette.Aqua);
        // judges' tower on the right of the platform: three lights, top to bottom
        double tx = cx + half - 22, ty = groundY - 40;
        dl.FillRect(tx - 1, ty - 1, 12, 32, Palette.Aqua);
        dl.FillRect(tx, ty, 10, 30, Palette.Black);
        for (int i = 0; i < 3; i++) dl.FillCircle(tx + 5, ty + 5 + i * 10, 3.2, i < lights ? Palette.LightOn : Palette.LightOff);
        dl.FillRect(tx + 3, ty + 31, 4, groundY - 6 - (ty + 31), Palette.Kerb);
        dl.PopClip();
    }

    /// <summary>A barbell with its plates; the number of plates follows the weight.</summary>
    public static void DrawBarbell(DrawList dl, double cx, double cy, double angleDeg, double weightKg)
    {
        var dir = Vec2.FromAngle(angleDeg);
        var c = new Vec2(cx, cy);
        const double half = 20;
        dl.Line(c - dir * half, c + dir * half, 1.6, Palette.Barbell);
        int plates = Math.Clamp(1 + (int)Math.Floor((weightKg - 100) / 40), 1, 4);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < plates; i++)
            {
                var p = c + dir * (side * (half - 3 - i * 2.6));
                double r = 5.5 - i * 0.6;
                dl.FillEllipse(p.X, p.Y, 1.3, r, i % 2 == 0 ? Palette.Plate : Palette.PlateDark);
            }
            var collar = c + dir * (side * (half - 3 + 2.2));
            dl.FillEllipse(collar.X, collar.Y, 0.9, 2.2, Palette.Barbell);
        }
    }

    public static string FormatMeters(double m) => m.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

    public static void DrawCritter(DrawList dl, FieldCritter c, double sx, double groundY, double pxPerMeterY = Layout.PxPerMeterY)
    {
        if (c.Kind == "clay")
        {
            // a broken clay: shards fly apart and drop
            double cy = groundY - c.Y * pxPerMeterY;
            double t = c.Age;
            for (int k = 0; k < 6; k++)
            {
                double a = k * Math.PI / 3 + 0.4;
                double x = sx + Math.Cos(a) * t * 34;
                double y = cy + Math.Sin(a) * t * 18 + t * t * 70;
                dl.FillRect(x - 1, y - 0.7, 2, 1.4, k % 3 == 0 ? Palette.ClayDark : Palette.Clay);
            }
        }
        else if (c.Kind == "mole")
        {
            double pop = Math.Min(1, c.Age * 3) * (c.Age > c.Lifetime - 0.5 ? (c.Lifetime - c.Age) * 2 : 1);
            double hy = groundY - 7 * Math.Clamp(pop, 0, 1);
            dl.FillEllipse(sx, groundY - 0.3, 5.5, 1.6, Palette.TrackDark);
            dl.FillEllipse(sx, hy + 3, 4, 4.2, Palette.Mole);
            dl.FillCircle(sx + 3.2, hy + 1.6, 1.2, Palette.MoleNose);
            dl.FillRect(sx + 0.5, hy + 0.6, 1, 1, Palette.Black);
            dl.FillRect(sx - 3, groundY - 2, 6, 2, Palette.Mole.Darker(0.8));
        }
        else
        {
            // bird: a flapping "V" that falls once hit (age > 0.4)
            double flap = Math.Sin(c.Age * 25) * 3;
            double fall = Math.Max(0, c.Age - 0.4) * 30;
            double by = groundY - c.Y * Layout.PxPerMeterY * (c.Y > 8 ? Layout.FlightSquash : 1) + fall;
            double bx = sx + c.Age * 14;
            dl.Line(bx - 5, by - flap, bx, by + 1, 1.2, Palette.Bird);
            dl.Line(bx, by + 1, bx + 5, by - flap, 1.2, Palette.Bird);
            dl.FillCircle(bx, by + 1, 1.3, Palette.Bird);
            dl.FillRect(bx + 1.2, by + 0.6, 1.6, 0.9, Palette.BirdBeak);
            dl.FillRect(bx - 0.4, by + 0.3, 0.6, 0.6, Palette.Black);
        }
    }
}
