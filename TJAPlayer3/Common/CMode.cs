using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace TJAPlayer3.Common
{
    // CowTaiko: song-source mode switching.
    //   0 = Creative charts, 1 = ESE (official charts the user fetched
    //       themselves), 2 = CowTaiko official charts (taiko-charts repo,
    //       placed manually under CowTaikoOfficial\ for now).
    // Switching rewrites TJAPath to the mode's folder and re-enumerates
    // the song list (the main loop refreshes song select on completion).
    // Dan-i dojo folders are per-mode too. F10 cycles in entry / select.
    public static class CMode
    {
        public const int Creative = 0;
        public const int Ese = 1;
        public const int Official = 2;

        public static int Current
        {
            get
            {
                int m = TJAPlayer3.ConfigIni.nSongMode;
                return (m < 0 || m > 2) ? Creative : m;
            }
        }

        public static string DisplayName(int mode)
        {
            switch (mode)
            {
                case Ese: return "ESE";
                case Official: return "CowTaiko公式譜面";
                default: return "創作譜面";
            }
        }

        public static string AsciiName(int mode)
        {
            switch (mode)
            {
                case Ese: return "ESE";
                case Official: return "OFFICIAL";
                default: return "CREATIVE";
            }
        }

        public static string SongPath(int mode)
        {
            var c = TJAPlayer3.ConfigIni;
            switch (mode)
            {
                case Ese: return EseViewPathOrSource(c);
                case Official: return c.strModePathOfficial;
                default: return c.strModePathCreative;
            }
        }

        // ESE mode reads the sync view (<exe dir>\ESE\, genre
        // junctions built by CEseSync) when it exists; otherwise it
        // falls back to the fetched ESE folder directly.
        private static string EseViewPathOrSource(CConfigIni c)
        {
            try
            {
                string dest = c.strEseSyncDest;
                if (!string.IsNullOrWhiteSpace(dest))
                {
                    string abs = Path.IsPathRooted(dest) ? dest
                        : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, dest);
                    if (Directory.Exists(abs) &&
                        Directory.GetDirectories(abs).Length > 0)
                        return abs.EndsWith("\\") ? abs : abs + "\\";
                }
            }
            catch { }
            return c.strModePathESE;
        }

        public static string DanPath(int mode)
        {
            var c = TJAPlayer3.ConfigIni;
            switch (mode)
            {
                case Ese: return c.strModeDanPathESE;
                case Official: return c.strModeDanPathOfficial;
                default: return c.strModeDanPathCreative;
            }
        }

        // Absolute dan folder for the current mode (relative = exe dir).
        public static string DanFolderAbsolute()
        {
            string p = DanPath(Current);
            if (string.IsNullOrWhiteSpace(p)) return null;
            return Path.IsPathRooted(p) ? p : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, p);
        }

        public static string OfficialFolderAbsolute()
        {
            string p = SongPath(Official);
            if (string.IsNullOrWhiteSpace(p)) p = @"CowTaikoOfficial\";
            return Path.IsPathRooted(p) ? p : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, p);
        }

        // Apply the current mode: TJAPath + re-enumeration when possible.
        // If enumeration is still running, only TJAPath changes and the
        // new list takes effect from the next enumeration / restart.
        public static void Apply()
        {
            string path = SongPath(Current);
            if (string.IsNullOrWhiteSpace(path)) return;
            TJAPlayer3.ConfigIni.str曲データ検索パス = path;
            Trace.TraceInformation("CowTaiko mode: {0} TJAPath={1}", AsciiName(Current), path);
            try
            {
                if (TJAPlayer3.EnumSongs != null && TJAPlayer3.EnumSongs.IsSongListEnumCompletelyDone)
                {
                    TJAPlayer3.stage選曲.bIsEnumeratingSongs = true;
                    TJAPlayer3.EnumSongs.StartEnumFromDisk();
                }
            }
            catch (Exception e) { Trace.TraceError(e.ToString()); }
        }

        public static void Next()
        {
            TJAPlayer3.ConfigIni.nSongMode = (Current + 1) % 3;
            Apply();
        }

        // dan.json files under the current mode's dan folder, sorted by
        // danIndex then path. Empty when the folder is missing/empty
        // (ESE / official dan folders are foundation-only for now).
        public static List<CDanData> LoadDanList()
        {
            var list = new List<CDanData>();
            string folder = DanFolderAbsolute();
            if (folder == null || !Directory.Exists(folder)) return list;
            try
            {
                foreach (string f in Directory.GetFiles(folder, "dan.json", SearchOption.AllDirectories))
                {
                    try
                    {
                        var d = CDanData.Load(f);
                        if (d != null && d.DanSongs != null && d.DanSongs.Count > 0) list.Add(d);
                    }
                    catch (Exception e) { Trace.TraceWarning("dan.json load failed: " + f + " " + e.Message); }
                }
            }
            catch (Exception e) { Trace.TraceError(e.ToString()); }
            list.Sort((a, b) =>
            {
                int c = a.DanIndex.CompareTo(b.DanIndex);
                return c != 0 ? c : string.Compare(a.DirectoryPath, b.DirectoryPath, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }
    }
}
