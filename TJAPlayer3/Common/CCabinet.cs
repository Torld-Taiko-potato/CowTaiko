using System.Drawing;

namespace TJAPlayer3
{
    // DonkatsuBeat: cabinet presentation mode (Color / Nijiiro).
    //
    // Reference: YataiDON switches cabinets at the skin-package level
    // (a separate Nijiiro skin defines entry / song-select / game / result
    // presentation while the engine stays the same). DonkatsuBeat mirrors
    // that split with a single preset switch: CabinetMode in Config.ini
    // (0 = Color, 1 = Nijiiro), toggled live with F9 on the entry and
    // song-select screens. All visuals are drawn in code; no assets copied.
    internal enum ECabinetMode
    {
        Color = 0,
        Nijiiro = 1,
    }

    internal static class CCabinet
    {
        public static ECabinetMode Mode
        {
            get
            {
                var cfg = TJAPlayer3.ConfigIni;
                if (cfg == null) return ECabinetMode.Color;
                return cfg.nCabinetMode == 1 ? ECabinetMode.Nijiiro : ECabinetMode.Color;
            }
            set
            {
                var cfg = TJAPlayer3.ConfigIni;
                if (cfg != null) cfg.nCabinetMode = (int)value;
            }
        }

        public static bool IsNijiiro => Mode == ECabinetMode.Nijiiro;

        public static string DisplayName => IsNijiiro ? "ニジイロ" : "色筐体";
        public static string AsciiName => IsNijiiro ? "NIJIIRO" : "COLOR";

        public static ECabinetMode Toggle()
        {
            Mode = IsNijiiro ? ECabinetMode.Color : ECabinetMode.Nijiiro;
            return Mode;
        }

        // ---- Entry screen palette ----
        public static Color EntryBgTop => IsNijiiro
            ? Color.FromArgb(70, 170, 255) : Color.FromArgb(90, 20, 120);
        public static Color EntryBgBottom => IsNijiiro
            ? Color.FromArgb(255, 240, 200) : Color.FromArgb(255, 140, 40);
        public static Color EntryGround => IsNijiiro
            ? Color.FromArgb(90, 160, 90) : Color.FromArgb(70, 30, 20);
        public static Color HeaderOutline => IsNijiiro
            ? Color.FromArgb(30, 90, 200) : Color.FromArgb(220, 30, 40);
        public static Color GuideBar => IsNijiiro
            ? Color.FromArgb(220, 40, 90, 180) : Color.FromArgb(200, 20, 20, 20);
        public static Color Plate => IsNijiiro
            ? Color.FromArgb(240, 80, 140) : Color.FromArgb(200, 30, 35);

        // Boards: Color = wooden plaques, Nijiiro = white boards with a
        // rainbow stripe (stripe drawn by the entry stage).
        public static Color PlaqueSelectedTop => IsNijiiro
            ? Color.FromArgb(255, 250, 210) : Color.FromArgb(255, 235, 90);
        public static Color PlaqueSelectedBottom => IsNijiiro
            ? Color.FromArgb(255, 210, 120) : Color.FromArgb(255, 200, 40);
        public static Color PlaqueTop => IsNijiiro
            ? Color.FromArgb(255, 255, 255) : Color.FromArgb(190, 130, 70);
        public static Color PlaqueBottom => IsNijiiro
            ? Color.FromArgb(225, 235, 250) : Color.FromArgb(140, 85, 40);
        public static Color PlaqueBorder => IsNijiiro
            ? Color.FromArgb(60, 90, 160) : Color.FromArgb(70, 40, 15);

        // ---- Entry screen motion / layout ----
        // Nijiiro: selected board pops bigger and the menu wraps around
        // (wrap handled by the entry stage). Color: stops at both ends.
        public static int SelectedPlaqueWidth => IsNijiiro ? 240 : 220;
        public static int SelectedPlaqueHeight => IsNijiiro ? 460 : 440;
        public static int SelectedPlaqueY => IsNijiiro ? 95 : 105;
        public static int PlaqueGap => IsNijiiro ? 14 : 18;

        // ---- Song-select / difficulty-select presentation ----
        // Color: wooden song boards on a sunset festival backdrop,
        // difficulty cards stop at both ends. Nijiiro: white boards
        // with a rainbow stripe on a bright sky, bigger centre card,
        // difficulty cursor wraps around.
        public static Color SelectBgTop => EntryBgTop;
        public static Color SelectBgBottom => EntryBgBottom;
        public static Color SelectBoardTop => PlaqueTop;
        public static Color SelectBoardBottom => PlaqueBottom;
        public static Color SelectBoardSelectedTop => PlaqueSelectedTop;
        public static Color SelectBoardSelectedBottom =>
            PlaqueSelectedBottom;
        public static Color SelectBoardBorder => PlaqueBorder;
        public static int SelectCenterCardWidth => IsNijiiro ? 560 : 520;
        public static int SelectCenterCardHeight => IsNijiiro ? 300 : 280;
        public static int SelectSideCardWidth => IsNijiiro ? 300 : 280;
        public static int SelectCardGap => IsNijiiro ? 24 : 32;
        // Card slide-in after moving: Nijiiro snaps, Color swings.
        public static int SelectCardAnimMs => IsNijiiro ? 140 : 260;
        public static int SelectCardAnimPx => IsNijiiro ? 90 : 140;
        public static bool DiffCursorWraps => IsNijiiro;
        public static int DiffCardPopPx => IsNijiiro ? 26 : 14;

        // ---- Song-select motion ----
        // Nijiiro scrolls the genre background faster and plays the
        // entry animation quicker; Color keeps the legacy TJAP3 pace.
        public static int SelectBackgroundScrollIntervalMs => IsNijiiro ? 16 : 30;
        public static int SelectEntryAnimIntervalMs => IsNijiiro ? 2 : 3;
    }
}
