using PrankAndField.Core.Localization;
using PrankAndField.Engine.Graphics;

namespace PrankAndField.Engine.Rendering;

/// <summary>Which arcade the scenery above the field copies.</summary>
public enum StadiumStyle
{
    /// <summary>Track &amp; Field (1983): teal terraces packed with spectators over a lilac wall with the event name.</summary>
    Track,
    /// <summary>Hyper Sports (1984) hall: a wall of cyan panels with flags and palm trees over a grey crowd.</summary>
    HyperIndoor,
    /// <summary>Hyper Sports (1984) open air: striped sky with clouds, flags and palm trees over a grey crowd.</summary>
    HyperOutdoor,
}

/// <summary>
/// Backdrops and ground textures redrawn after the original cabinets: flat fills in the Konami palette,
/// speckled turf and tartan, and the scenery strip between the scoreboard and the field.
/// </summary>
public static partial class Stadium
{
    /// <summary>Scenery between the scoreboard and the field (stands, wall or sky) in the style of one of the two arcades.</summary>
    public static void DrawBackdrop(DrawList dl, Localizer loc, string eventName, int round, double scrollPx, double time, StadiumStyle style)
    {
        if (style == StadiumStyle.Track)
        {
            DrawStands(dl, scrollPx, time);
            DrawWall(dl, loc, eventName, round, scrollPx, time);
            return;
        }
        const double top = Layout.StandsTop, crowdTop = top + 14, kerbTop = Layout.WallBottom - 7;
        if (style == StadiumStyle.HyperIndoor) DrawFlagPanels(dl, top, crowdTop - top, scrollPx);
        else DrawOpenSky(dl, top, crowdTop - top, scrollPx);
        DrawGreyCrowd(dl, crowdTop, kerbTop - crowdTop, scrollPx);
        // kerb in front of the crowd, with the event name painted on it
        dl.FillRect(0, kerbTop, Screen.Width, 7, Palette.Kerb);
        dl.FillRect(0, kerbTop, Screen.Width, 1, Palette.Khaki);
        dl.FillRect(0, Layout.WallBottom - 1, Screen.Width, 1, Palette.Black);
        DrawFittedText(dl, Screen.Width / 2, kerbTop + 1.3, eventName, Palette.Black, 0.6, Screen.Width - 16);
    }

    /// <summary>Text centred on <paramref name="cx"/>, shrunk when it would be wider than <paramref name="maxW"/>.</summary>
    private static void DrawFittedText(DrawList dl, double cx, double y, string text, Rgba color, double size, double maxW)
    {
        double w = PixelFont.CanDraw(text) ? PixelFont.Measure(text, size) : text.Length * PixelFont.CellW * size;
        if (w > maxW) size *= maxW / w;
        PixelFont.Draw(dl, cx, y, text, color, size, TextAlign.Center);
    }

    /// <summary>The hall wall of Hyper Sports: cyan panels holding two flags or a palm tree.</summary>
    private static void DrawFlagPanels(DrawList dl, double top, double h, double scrollPx)
    {
        dl.FillRect(0, top, Screen.Width, h, Palette.Khaki);
        dl.FillRect(0, top, Screen.Width, 1, Palette.Kerb);
        const double panelW = 30, pitch = 42;
        double off = Mod(scrollPx * 0.5, pitch);
        int first = (int)Math.Floor(scrollPx * 0.5 / pitch);
        for (int i = -1; i <= Screen.Width / pitch + 1; i++)
        {
            double x = i * pitch - off + 6;
            int n = first + i;
            dl.FillRect(x - 1, top + 2, panelW + 2, h - 4, Palette.Black);
            dl.FillRect(x, top + 3, panelW, h - 6, Palette.Aqua);
            for (double y = top + 4; y < top + h - 3; y += 2) dl.FillRect(x, y, panelW, 1, Palette.AquaDark);
            if ((n & 1) == 0)
            {
                DrawMiniFlag(dl, x + 5, top + 5, n);
                DrawMiniFlag(dl, x + 18, top + 5, n + 3);
            }
            else DrawPalm(dl, x + panelW / 2, top + h - 3, 7);
        }
    }

    /// <summary>The open-air top of Hyper Sports: striped sky, clouds, the studio board, flags on poles and palm trees.</summary>
    private static void DrawOpenSky(DrawList dl, double top, double h, double scrollPx)
    {
        dl.FillRect(0, top, Screen.Width, h, Palette.Aqua);
        for (double y = top + 1; y < top + h; y += 2) dl.FillRect(0, y, Screen.Width, 1, Palette.AquaDark);
        const double cycle = 320;
        double cloudOff = Mod(scrollPx * 0.25, cycle), off = Mod(scrollPx * 0.5, cycle);
        for (double baseX = -cycle; baseX < Screen.Width + cycle; baseX += cycle)
        {
            foreach (double cx in (double[])[20, 150, 262])
            {
                double x = baseX + cx - cloudOff;
                dl.FillEllipse(x, top + 3.5, 6, 2, Palette.Cream);
                dl.FillEllipse(x + 4, top + 2.5, 4, 2, Palette.Cream);
                dl.FillEllipse(x - 4, top + 4, 3, 1.4, Palette.Cream);
            }
            double sx = baseX - off;
            // the studio board on two legs
            dl.FillRect(sx + 35, top + 11, 2, 3, Palette.Kerb);
            dl.FillRect(sx + 79, top + 11, 2, 3, Palette.Kerb);
            dl.FillRect(sx + 27, top + 2, 62, 10, Palette.Black);
            dl.FillRect(sx + 28, top + 3, 60, 8, Palette.Cream);
            PixelFont.Draw(dl, sx + 58, top + 4.3, AdStudio, Palette.DeepBlue, 0.75, TextAlign.Center);
            int k = 0;
            foreach (double fx in (double[])[8, 100, 124, 172, 196, 244, 290])
            {
                dl.FillRect(sx + fx - 0.8, top + 5, 0.8, h - 5, Palette.Cream);
                DrawMiniFlag(dl, sx + fx, top + 5, k++);
            }
            foreach (double px in (double[])[148, 220, 268]) DrawPalm(dl, sx + px, top + h, 8);
        }
    }

    /// <summary>A small flat flag, 7 x 5 pixels.</summary>
    private static void DrawMiniFlag(DrawList dl, double x, double y, int variant)
    {
        const double w = 7, h = 5;
        switch (((variant % 5) + 5) % 5)
        {
            case 0: // red disc on white
                dl.FillRect(x, y, w, h, Palette.Cream);
                dl.FillRect(x + 2.5, y + 1.5, 2, 2, Palette.SignalRed);
                break;
            case 1: // vertical blue, white, red
                dl.FillRect(x, y, w, h, Palette.Cream);
                dl.FillRect(x, y, 2.3, h, Palette.DeepBlue);
                dl.FillRect(x + 4.7, y, 2.3, h, Palette.SignalRed);
                break;
            case 2: // stripes and canton
                dl.FillRect(x, y, w, h, Palette.Cream);
                dl.FillRect(x, y, w, 1, Palette.SignalRed);
                dl.FillRect(x, y + 2, w, 1, Palette.SignalRed);
                dl.FillRect(x, y + 4, w, 1, Palette.SignalRed);
                dl.FillRect(x, y, 3, 3, Palette.DeepBlue);
                break;
            case 3: // red, yellow, red
                dl.FillRect(x, y, w, h, Palette.SignalRed);
                dl.FillRect(x, y + 1.3, w, 2.4, Palette.Lime);
                break;
            default: // black, red, yellow
                dl.FillRect(x, y, w, 1.7, Palette.Black);
                dl.FillRect(x, y + 1.7, w, 1.7, Palette.SignalRed);
                dl.FillRect(x, y + 3.4, w, 1.6, Palette.Lime);
                break;
        }
    }

    /// <summary>A palm tree standing on <paramref name="baseY"/>.</summary>
    private static void DrawPalm(DrawList dl, double x, double baseY, double height)
    {
        dl.FillRect(x - 0.6, baseY - height + 2, 1.2, height - 2, Palette.Bow);
        dl.FillRect(x - 4, baseY - height + 1, 8, 1.2, Palette.GrassDark);
        dl.FillRect(x - 3, baseY - height, 6, 1.2, Palette.GrassDark);
        dl.FillRect(x - 5, baseY - height + 2.2, 2, 1.2, Palette.GrassDark);
        dl.FillRect(x + 3, baseY - height + 2.2, 2, 1.2, Palette.GrassDark);
        dl.FillRect(x - 1, baseY - height - 1, 2, 1.2, Palette.GrassDark);
    }

    /// <summary>The Hyper Sports crowd: a blue-grey bank dotted with pale heads, scrolling at half speed.</summary>
    private static void DrawGreyCrowd(DrawList dl, double top, double h, double scrollPx)
    {
        dl.FillRect(0, top, Screen.Width, h, Palette.CrowdGrey);
        dl.FillRect(0, top, Screen.Width, 1, Palette.Kerb);
        double off = Mod(scrollPx * 0.5, 4);
        int row = 0;
        for (double y = top + 2; y + 2 <= top + h; y += 3, row++)
        {
            double stagger = (row & 1) * 2;
            for (double x = -off - 4 + stagger; x < Screen.Width; x += 4)
            {
                dl.FillRect(x, y, 2, 1.4, Palette.Khaki);
                dl.FillRect(x + 2, y + 1.4, 1, 1, Palette.Black);
            }
        }
    }

    /// <summary>Top of the skeet range: sky, the mountain range and the event name where the arcade prints the stage.</summary>
    public static void DrawSkeetSky(DrawList dl, string eventName)
    {
        double top = Layout.StandsTop, bottom = Layout.FieldTop;
        dl.FillRect(0, top, Screen.Width, bottom - top, Palette.Aqua);
        for (double y = top + 1; y < top + 14; y += 2) dl.FillRect(0, y, Screen.Width, 1, Palette.AquaDark);
        double[] far = [16, 11, 15, 7, 13, 9, 4, 12, 8, 14, 10, 5, 13, 9, 15, 6, 12];
        double[] near = [27, 23, 28, 22, 26, 24, 29, 23, 27, 22, 28, 25, 23, 28, 24, 27, 23];
        dl.FillPolygon(Palette.GrassDark, Ridge(far, top, bottom));
        dl.FillPolygon(Palette.Grass, Ridge(near, top, bottom));
        // a few dark trees on the slopes
        for (int i = 0; i < 14; i++)
        {
            uint hsh = Hash(i, 57);
            dl.FillRect(hsh % 250 + 2, top + 18 + (hsh >> 9) % 8, 1, 1, Palette.Black);
        }
        PixelFont.Draw(dl, 3, top + 1.5, eventName, Palette.DeepBlue, 0.7);
    }

    private static Vec2[] Ridge(double[] heights, double top, double bottom)
    {
        var pts = new Vec2[heights.Length + 2];
        for (int i = 0; i < heights.Length; i++) pts[i] = new Vec2(i * 16, top + heights[i]);
        pts[^2] = new Vec2(Screen.Width, bottom);
        pts[^1] = new Vec2(0, bottom);
        return pts;
    }

    /// <summary>Top of the archery range: the black edge of the screen with the event name, grass below and the target rail.</summary>
    public static void DrawArcheryTop(DrawList dl, string eventName, double targetX)
    {
        double top = Layout.StandsTop, bottom = Layout.FieldTop;
        dl.FillRect(0, top, Screen.Width, 10, Palette.Black);
        dl.FillRect(0, top + 10, Screen.Width, bottom - top - 10, Palette.Grass);
        dl.FillRect(ArcheryLineX, top + 10, 1, bottom - top - 10, Palette.Cream);
        dl.FillRect(targetX - 3, top + 10, 8, bottom - top - 10, Palette.Black);
        DrawFittedText(dl, Screen.Width / 2, top + 2, eventName, Palette.Cream, 0.8, Screen.Width - 16);
    }

    /// <summary>Screen x of the white shooting line of the archery range.</summary>
    private const double ArcheryLineX = 36;

    /// <summary>Turf of the arcade: flat bright green sprinkled with darker pixels that scroll with the world.</summary>
    public static void DrawTurf(DrawList dl, double top, double h, double cameraX)
    {
        dl.FillRect(0, top, Screen.Width, h, Palette.Grass);
        Speckle(dl, 0, top, Screen.Width, h, cameraX * Layout.PxPerMeterX, Palette.GrassDark, 16, 7);
    }

    /// <summary>Tartan of the arcade: flat brick red sprinkled with darker pixels that scroll with the world.</summary>
    private static void FillTartan(DrawList dl, double x, double y, double w, double h, double cameraX)
    {
        if (w <= 0 || h <= 0) return;
        dl.FillRect(x, y, w, h, Palette.Track);
        Speckle(dl, x, y, w, h, cameraX * Layout.PxPerMeterX, Palette.TrackDark, 14, 5);
    }

    /// <summary>One-pixel dots on a staggered grid fixed to the world, inside the given rectangle.</summary>
    private static void Speckle(DrawList dl, double x0, double y0, double w, double h, double cameraPx, Rgba color, double stepX, double stepY)
    {
        int row = 0;
        for (double y = y0 + 2; y < y0 + h - 1; y += stepY, row++)
        {
            double off = Mod(cameraPx + row * 5, stepX);
            for (double x = x0 - off + stepX; x < x0 + w - 1; x += stepX) dl.FillRect(x, y, 1, 1, color);
        }
    }

    /// <summary>The far straight of the running track that crosses the top of every field event of the 1983 arcade.</summary>
    private static void DrawFarTrack(DrawList dl, double top, double cameraX)
    {
        const double lane = 5.2;
        FillTartan(dl, 0, top + FarTrackTop, Screen.Width, lane * 3, cameraX);
        for (int i = 0; i <= 3; i++) dl.FillRect(0, top + FarTrackTop + i * lane - 0.4, Screen.Width, 0.8, Palette.LaneLine);
    }

    private const double FarTrackTop = 5, FarTrackBottom = 22;
}
