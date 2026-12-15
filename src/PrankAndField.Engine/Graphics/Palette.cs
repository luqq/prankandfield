namespace PrankAndField.Engine.Graphics;

/// <summary>
/// The arcade palette, sampled from the original attract screens. Every colour is flat and opaque: the
/// 1983 look is made of solid fills and hard edges, never gradients, glows or translucent shadows.
/// </summary>
public static class Palette
{
    public static readonly Rgba Black = Rgba.Hex(0x000000);
    public static readonly Rgba White = Rgba.Hex(0xF8F8F8);
    public static readonly Rgba Grey = Rgba.Hex(0x9A9A9A);
    public static readonly Rgba DarkGrey = Rgba.Hex(0x5A5A5A);
    public static readonly Rgba LightGrey = Rgba.Hex(0xC8C8C8);

    // HUD
    public static readonly Rgba HudFrame = Rgba.Hex(0xE03838);
    public static readonly Rgba HudCyan = Rgba.Hex(0x40E8E8);
    public static readonly Rgba HudYellow = Rgba.Hex(0xF8E858);
    public static readonly Rgba HudGreen = Rgba.Hex(0x48E048);
    public static readonly Rgba HudOrange = Rgba.Hex(0xF8A040);
    public static readonly Rgba HudBlue = Rgba.Hex(0x4860F8);
    public static readonly Rgba HudPink = Rgba.Hex(0xF890B0);
    public static readonly Rgba HudRed = Rgba.Hex(0xF84040);
    /// <summary>Dark cyan used for the unlit state of HUD highlights (selected rows, cursors).</summary>
    public static readonly Rgba HudDim = Rgba.Hex(0x104040);
    /// <summary>Unlit block of the speed bar.</summary>
    public static readonly Rgba HudUnlit = Rgba.Hex(0x2D2D2D);

    // evening sky of the title screen: three flat bands, a sun disc and pixel stars
    public static readonly Rgba SkyTop = Rgba.Hex(0x070B24);
    public static readonly Rgba SkyMid = Rgba.Hex(0x3A2060);
    public static readonly Rgba SkyHorizon = Rgba.Hex(0xF07A3A);
    public static readonly Rgba Sun = Rgba.Hex(0xFFE08A);
    public static readonly Rgba Star = Rgba.Hex(0xF8F8FF);

    // stadium
    public static readonly Rgba Track = Rgba.Hex(0xDE6847);
    public static readonly Rgba TrackDark = Rgba.Hex(0xB84747);
    public static readonly Rgba LaneLine = Rgba.Hex(0xF4F4F4);
    public static readonly Rgba Grass = Rgba.Hex(0x00DE00);
    public static readonly Rgba GrassStripe = Rgba.Hex(0x00DE00);
    public static readonly Rgba GrassDark = Rgba.Hex(0x21B847);
    public static readonly Rgba Sand = Rgba.Hex(0xB8B8AB);
    public static readonly Rgba SandLight = Rgba.Hex(0xD8D8CC);
    public static readonly Rgba SandEdge = Rgba.Hex(0x979797);
    public static readonly Rgba Wall = Rgba.Hex(0x9797AB);
    public static readonly Rgba WallDark = Rgba.Hex(0x686878);
    public static readonly Rgba Roof = Rgba.Hex(0x3A3D4E);
    public static readonly Rgba RoofDark = Rgba.Hex(0x22242E);
    public static readonly Rgba StandRow = Rgba.Hex(0x00B8AB);
    public static readonly Rgba StandRowAlt = Rgba.Hex(0x00A89C);
    public static readonly Rgba Rail = Rgba.Hex(0x40E8E8);
    public static readonly Rgba Floodlight = Rgba.Hex(0xFFF6C8);
    public static readonly Rgba Mat = Rgba.Hex(0x3858E8);
    public static readonly Rgba MatDark = Rgba.Hex(0x2840B0);
    public static readonly Rgba Bar = Rgba.Hex(0xF8F8F8);
    public static readonly Rgba Upright = Rgba.Hex(0xE8E8E8);
    public static readonly Rgba UprightBase = Rgba.Hex(0x505050);
    /// <summary>Pale band painted on the high-jump apron where the take-off is legal.</summary>
    public static readonly Rgba TakeoffZone = Rgba.Hex(0xE0A080);
    public static readonly Rgba Hurdle = Rgba.Hex(0xF8F8F8);
    public static readonly Rgba HurdleBar = Rgba.Hex(0xF8F8F8);
    public static readonly Rgba HurdleStripe = Rgba.Hex(0x3050E0);
    public static readonly Rgba Cage = Rgba.Hex(0xB0B0B0);
    public static readonly Rgba Board = Rgba.Hex(0xF8F8F8);
    public static readonly Rgba Plasticine = Rgba.Hex(0xE8E870);
    public static readonly Rgba Scoreboard = Rgba.Hex(0x0A0A12);
    public static readonly Rgba ScoreboardText = Rgba.Hex(0xFFB048);

    public static readonly Rgba[] Crowd =
    [
        Rgba.Hex(0xFF0000), Rgba.Hex(0xFFFF00), Rgba.Hex(0x0040FF), Rgba.Hex(0xF8F8F8),
        Rgba.Hex(0xFF0000), Rgba.Hex(0x00FFFF), Rgba.Hex(0x0040FF), Rgba.Hex(0xFFFF00),
    ];

    /// <summary>Skin tones of the crowd, so the terraces look like people rather than confetti.</summary>
    public static readonly Rgba[] CrowdSkin =
    [
        Rgba.Hex(0xF2C4A0), Rgba.Hex(0xE0A880), Rgba.Hex(0xB07850), Rgba.Hex(0x7C4A2A), Rgba.Hex(0xF8D8B8),
    ];

    // athletes
    public static readonly Rgba Skin = Rgba.Hex(0xF2C4A0);
    /// <summary>Player 2 has a darker skin tone, like the second runner of the arcade original.</summary>
    public static readonly Rgba SkinP2 = Rgba.Hex(0x9C5C34);
    public static readonly Rgba HairBrown = Rgba.Hex(0x4A2A12);
    public static readonly Rgba HairBlack = Rgba.Hex(0x1A1A1A);
    public static readonly Rgba Mustache = Rgba.Hex(0x30200A);
    public static readonly Rgba Singlet = Rgba.Hex(0xF8F8F8);
    public static readonly Rgba ShortsP1 = Rgba.Hex(0x3050F0);
    public static readonly Rgba ShortsP2 = Rgba.Hex(0xF03030);
    public static readonly Rgba Shoe = Rgba.Hex(0xF8F8F8);
    public static readonly Rgba Number = Rgba.Hex(0x303030);

    // implements
    public static readonly Rgba Javelin = Rgba.Hex(0xE8E8E8);
    public static readonly Rgba JavelinTip = Rgba.Hex(0xA0A0A0);
    public static readonly Rgba Hammer = Rgba.Hex(0x404040);
    public static readonly Rgba HammerHot = Rgba.Hex(0xF84040);
    public static readonly Rgba Wire = Rgba.Hex(0xC0C0C0);

    // effects (flat pixels)
    public static readonly Rgba Dust = Rgba.Hex(0xE2D2B0);
    public static readonly Rgba SandSpray = Rgba.Hex(0xEADFC0);
    public static readonly Rgba MatSpray = Rgba.Hex(0x90A8FF);
    public static readonly Rgba Spark = Rgba.Hex(0xFFF0A0);

    // critters
    public static readonly Rgba Mole = Rgba.Hex(0x6A4A2A);
    public static readonly Rgba MoleNose = Rgba.Hex(0xF0A0A0);
    public static readonly Rgba Bird = Rgba.Hex(0xF8F8F8);
    public static readonly Rgba BirdBeak = Rgba.Hex(0xF8A020);

    // Hyper Sports
    public static readonly Rgba Water = Rgba.Hex(0x2878E0);
    public static readonly Rgba WaterDark = Rgba.Hex(0x1C5CB8);
    public static readonly Rgba WaterLight = Rgba.Hex(0x58A8F8);
    public static readonly Rgba LaneRope = Rgba.Hex(0xF8E858);
    public static readonly Rgba PoolDeck = Rgba.Hex(0xD8D8D0);
    public static readonly Rgba Clay = Rgba.Hex(0xF07028);
    public static readonly Rgba ClayDark = Rgba.Hex(0xB04810);
    public static readonly Rgba ClayGold = Rgba.Hex(0xF8D020);
    public static readonly Rgba House = Rgba.Hex(0x707880);
    public static readonly Rgba Sight = Rgba.Hex(0xF8F8F8);
    public static readonly Rgba SightHot = Rgba.Hex(0xF84040);
    public static readonly Rgba Gun = Rgba.Hex(0x303030);
    public static readonly Rgba Flash = Rgba.Hex(0xF8F080);
    public static readonly Rgba Horse = Rgba.Hex(0xB06030);
    public static readonly Rgba HorseTop = Rgba.Hex(0xD89050);
    public static readonly Rgba HorseLeg = Rgba.Hex(0x808080);
    public static readonly Rgba Springboard = Rgba.Hex(0xE8E8E8);
    public static readonly Rgba TargetWhite = Rgba.Hex(0xF8F8F8);
    public static readonly Rgba TargetBlack = Rgba.Hex(0x21B847);
    public static readonly Rgba TargetBlue = Rgba.Hex(0x3060E0);
    public static readonly Rgba TargetRed = Rgba.Hex(0xE83030);
    public static readonly Rgba TargetGold = Rgba.Hex(0xF8D820);
    public static readonly Rgba TargetStand = Rgba.Hex(0xDE9747);
    public static readonly Rgba Arrow = Rgba.Hex(0xE8D8A0);
    public static readonly Rgba Fletching = Rgba.Hex(0xF84040);
    public static readonly Rgba Bow = Rgba.Hex(0x9C6830);
    public static readonly Rgba Platform = Rgba.Hex(0xA87848);
    public static readonly Rgba PlatformEdge = Rgba.Hex(0x785030);
    public static readonly Rgba Barbell = Rgba.Hex(0xC8C8C8);
    public static readonly Rgba Plate = Rgba.Hex(0xE83030);
    public static readonly Rgba PlateDark = Rgba.Hex(0x3050E0);
    public static readonly Rgba LightOn = Rgba.Hex(0xF8F8F8);
    public static readonly Rgba LightOff = Rgba.Hex(0x404040);

    // Konami palette of the 1984 backdrops and of the redrawn fields
    public static readonly Rgba Aqua = Rgba.Hex(0x00FFDE);
    public static readonly Rgba AquaDark = Rgba.Hex(0x00DEDE);
    public static readonly Rgba Teal = Rgba.Hex(0x00B897);
    public static readonly Rgba Khaki = Rgba.Hex(0xB8B897);
    public static readonly Rgba Kerb = Rgba.Hex(0x979797);
    public static readonly Rgba CrowdGrey = Rgba.Hex(0x689797);
    public static readonly Rgba Cream = Rgba.Hex(0xFFFFDE);
    public static readonly Rgba DeepBlue = Rgba.Hex(0x2121DE);
    public static readonly Rgba SignalRed = Rgba.Hex(0xFF0000);
    public static readonly Rgba Lime = Rgba.Hex(0xDEFF00);

    // flags
    public static readonly Rgba FlagRed = Rgba.Hex(0xE02020);
    public static readonly Rgba FlagBlue = Rgba.Hex(0x2040C0);
    public static readonly Rgba FlagYellow = Rgba.Hex(0xF8D020);
    public static readonly Rgba FlagGold = Rgba.Hex(0xF8D020);
    public static readonly Rgba FlagSilver = Rgba.Hex(0xD0D0D8);
}
