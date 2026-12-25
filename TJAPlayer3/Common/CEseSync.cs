using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;

namespace TJAPlayer3.Common
{
    // CowTaiko: ESE periodic sync.
    //
    // Fetching ESE itself is done by the user with ESEManager. This
    // class only syncs what is already on disk: it scans the ESE
    // folder the user fetched, detects new / updated / deleted files
    // against the previous sync state, and reflects the result into
    // CowTaiko's ESE view folder (<exe dir>\ESE\ by default).
    //
    // The view is NOT a copy (ESE is ~10GB): each genre folder in the
    // view is a directory junction to the source genre folder, plus a
    // copied root box.def. Excluded top-level folders (e.g. the
    // Live Festival / Taiko Towers folders the user removed) simply
    // get no junction, so they stay out of CowTaiko even if ESEManager
    // recreates them. Nothing is downloaded and nothing is
    // redistributed; source files are never deleted or modified,
    // except that a missing genre box.def is created in the Japanese
    // #TITLE/#GENRE/#EXPLANATION form (existing box.def files are
    // left untouched).
    //
    // Entry points:
    //   TJAPlayer3.exe --ese-sync [--quiet] [--dry-run]
    //                             [--source <path>] [--dest <path>]
    //   Startup check: background thread, at most once per
    //   EseSyncIntervalHours (Config.ini, default 24h, 0 = every
    //   startup). State/log: <exe dir>\DonkatsuBeat\ese-sync-state.tsv
    //   and ese-sync.log.
    public static class CEseSync
    {
        public const string DefaultSource = @"F:\TaikoNauts-Beta-20260408\publish\songs\本家譜面\";
        public const string DefaultDestRelative = @"ESE\";
        public const string DefaultExclude = "08 Live Festival*;10 Taiko Tower*;category.def";

        public class Result
        {
            public string Source;
            public string Dest;
            public bool DryRun;
            public int Genres;
            public int Files;
            public int TjaCount;
            public long TotalBytes;
            public int NewFiles;
            public int UpdatedFiles;
            public int DeletedFiles;
            public int ExcludedTopLevel;
            public int BoxDefCreated;
            public int JunctionsCreated;
            public List<string> NewSongs = new List<string>();
            public List<string> Warnings = new List<string>();
            public string LogPath;
            public string Summary()
            {
                return string.Format(
                    "ESE sync{0}: genres={1} files={2} tja={3} size={4:F1}MB new={5} updated={6} deleted={7} excluded={8} box.def created={9} junctions={10}",
                    DryRun ? " (dry-run)" : "", Genres, Files, TjaCount,
                    TotalBytes / 1048576.0, NewFiles, UpdatedFiles, DeletedFiles,
                    ExcludedTopLevel, BoxDefCreated, JunctionsCreated);
            }
        }

        private class Settings
        {
            public bool Enabled = true;
            public int IntervalHours = 24;
            public string Source = DefaultSource;
            public string Dest = DefaultDestRelative;
            public string Exclude = DefaultExclude;
        }

        private static string ExeDir
        {
            get { return AppDomain.CurrentDomain.BaseDirectory; }
        }

        private static string StateDir
        {
            get { return Path.Combine(ExeDir, "DonkatsuBeat"); }
        }

        // ---- Config.ini (read directly; sync runs before/without the
        // game, so it cannot rely on CConfigIni being loaded) ----
        private static Settings LoadSettings()
        {
            var s = new Settings();
            string ini = Path.Combine(ExeDir, "Config.ini");
            string modePathEse = null;
            try
            {
                if (File.Exists(ini))
                {
                    foreach (string raw in File.ReadAllLines(ini, DetectEncoding(ini)))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line[0] == ';' || line[0] == '[') continue;
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string key = line.Substring(0, eq).Trim();
                        string val = line.Substring(eq + 1).Trim();
                        if (key.Equals("EseSyncEnabled", StringComparison.OrdinalIgnoreCase))
                            s.Enabled = val != "0" && !val.Equals("false", StringComparison.OrdinalIgnoreCase);
                        else if (key.Equals("EseSyncIntervalHours", StringComparison.OrdinalIgnoreCase))
                        {
                            int n; if (int.TryParse(val, out n) && n >= 0) s.IntervalHours = n;
                        }
                        else if (key.Equals("EseSyncSource", StringComparison.OrdinalIgnoreCase) && val.Length > 0)
                            s.Source = val;
                        else if (key.Equals("EseSyncDest", StringComparison.OrdinalIgnoreCase) && val.Length > 0)
                            s.Dest = val;
                        else if (key.Equals("EseSyncExclude", StringComparison.OrdinalIgnoreCase))
                            s.Exclude = val;
                        else if (key.Equals("ModePathESE", StringComparison.OrdinalIgnoreCase) && val.Length > 0)
                            modePathEse = val;
                    }
                }
            }
            catch (Exception e) { Trace.TraceWarning("ESE sync config read failed: " + e.Message); }
            // No explicit sync source: follow the ESE mode folder when
            // it is an absolute path (the fetched ESE folder).
            if (s.Source == DefaultSource && modePathEse != null && Path.IsPathRooted(modePathEse))
                s.Source = modePathEse;
            return s;
        }

        private static Encoding DetectEncoding(string path)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var bom = new byte[3];
                    int n = fs.Read(bom, 0, 3);
                    if (n >= 3 && bom[0] == 0xEF && bom[1] == 0xBB && bom[2] == 0xBF)
                        return new UTF8Encoding(true);
                }
            }
            catch { }
            try { return Encoding.GetEncoding(932); }
            catch { return Encoding.Default; }
        }

        // ---- Startup check (background, throttled) ----
        public static void RunStartupCheckInBackground()
        {
            try
            {
                var s = LoadSettings();
                if (!s.Enabled) return;
                if (s.IntervalHours > 0)
                {
                    DateTime? last = ReadLastSyncUtc();
                    if (last.HasValue && (DateTime.UtcNow - last.Value).TotalHours < s.IntervalHours)
                        return;
                }
                var t = new Thread(() =>
                {
                    try
                    {
                        var r = Run(s.Source, s.Dest, s.Exclude, false);
                        Trace.TraceInformation(r.Summary());
                    }
                    catch (Exception e) { Trace.TraceWarning("ESE sync failed: " + e.Message); }
                });
                t.IsBackground = true;
                t.Name = "CowTaiko ESE sync";
                t.Start();
            }
            catch (Exception e) { Trace.TraceWarning("ESE sync startup check failed: " + e.Message); }
        }

        // CLI entry (--ese-sync). Returns a human summary.
        public static Result RunFromCommandLine(string source, string dest, bool dryRun)
        {
            var s = LoadSettings();
            return Run(
                string.IsNullOrWhiteSpace(source) ? s.Source : source,
                string.IsNullOrWhiteSpace(dest) ? s.Dest : dest,
                s.Exclude, dryRun);
        }

        // ---- Core sync ----
        public static Result Run(string source, string dest, string exclude, bool dryRun)
        {
            if (string.IsNullOrWhiteSpace(source)) source = DefaultSource;
            if (string.IsNullOrWhiteSpace(dest)) dest = DefaultDestRelative;
            string src = Path.GetFullPath(source);
            string dst = Path.IsPathRooted(dest) ? Path.GetFullPath(dest)
                                                 : Path.GetFullPath(Path.Combine(ExeDir, dest));
            if (!Directory.Exists(src))
                throw new DirectoryNotFoundException("ESE source folder not found: " + src);
            string srcNorm = src.TrimEnd('\\') + "\\";
            string dstNorm = dst.TrimEnd('\\') + "\\";
            if (srcNorm.Equals(dstNorm, StringComparison.OrdinalIgnoreCase) ||
                dstNorm.StartsWith(srcNorm, StringComparison.OrdinalIgnoreCase) ||
                srcNorm.StartsWith(dstNorm, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("ESE sync dest must not overlap the source: " + dst);

            var excludes = ParseExclude(exclude);
            var result = new Result { Source = src, Dest = dst, DryRun = dryRun };

            // Scan source (metadata only; audio is never copied).
            var manifest = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var genreDirs = new List<string>();
            foreach (string entry in Directory.GetDirectories(src))
            {
                string name = Path.GetFileName(entry);
                if (IsExcluded(name, excludes)) { result.ExcludedTopLevel++; continue; }
                genreDirs.Add(entry);
            }
            genreDirs.Sort(StringComparer.OrdinalIgnoreCase);
            result.Genres = genreDirs.Count;

            foreach (string genreDir in genreDirs)
                ScanInto(genreDir, src, manifest, result);
            // Root-level files (box.def etc.), minus excluded ones.
            foreach (string f in Directory.GetFiles(src))
            {
                string name = Path.GetFileName(f);
                if (IsExcluded(name, excludes)) { result.ExcludedTopLevel++; continue; }
                AddFile(f, src, manifest, result);
            }

            // Diff against previous state.
            var prev = ReadState();
            foreach (var kv in manifest)
            {
                string old;
                if (!prev.TryGetValue(kv.Key, out old))
                {
                    result.NewFiles++;
                    if (kv.Key.EndsWith(".tja", StringComparison.OrdinalIgnoreCase) &&
                        result.NewSongs.Count < 200)
                        result.NewSongs.Add(kv.Key);
                }
                else if (old != kv.Value) result.UpdatedFiles++;
            }
            foreach (string key in prev.Keys)
                if (!manifest.ContainsKey(key)) result.DeletedFiles++;

            if (!dryRun)
            {
                Directory.CreateDirectory(dst);
                // Root box.def: copy from source, or generate Japanese.
                string srcBox = Path.Combine(src, "box.def");
                string dstBox = Path.Combine(dst, "box.def");
                if (File.Exists(srcBox)) CopyIfChanged(srcBox, dstBox);
                else WriteBoxDef(dstBox, "本家譜面", "本家譜面", null);

                var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string genreDir in genreDirs)
                {
                    string name = Path.GetFileName(genreDir);
                    wanted.Add(name);
                    EnsureGenreBoxDef(genreDir, name, result);
                    EnsureJunction(Path.Combine(dst, name), genreDir, result);
                }
                RemoveStaleJunctions(dst, wanted, result);

                Directory.CreateDirectory(StateDir);
                WriteState(manifest);
                result.LogPath = AppendLog(result);
            }
            return result;
        }

        private static void ScanInto(string dir, string root,
            Dictionary<string, string> manifest, Result result)
        {
            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                AddFile(f, root, manifest, result);
        }

        private static void AddFile(string path, string root,
            Dictionary<string, string> manifest, Result result)
        {
            try
            {
                var fi = new FileInfo(path);
                string rel = path.Substring(root.TrimEnd('\\').Length + 1);
                manifest[rel] = fi.Length + "|" + fi.LastWriteTimeUtc.Ticks;
                result.Files++;
                result.TotalBytes += fi.Length;
                if (path.EndsWith(".tja", StringComparison.OrdinalIgnoreCase))
                    result.TjaCount++;
            }
            catch (Exception e) { result.Warnings.Add(path + ": " + e.Message); }
        }

        private static List<string> ParseExclude(string exclude)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(exclude)) return list;
            foreach (string part in exclude.Split(';'))
            {
                string p = part.Trim();
                if (p.Length > 0) list.Add(p);
            }
            return list;
        }

        private static bool IsExcluded(string name, List<string> excludes)
        {
            foreach (string p in excludes)
            {
                if (p.EndsWith("*"))
                {
                    if (name.StartsWith(p.TrimEnd('*'), StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                else if (name.Equals(p, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        // ---- Junction view ----
        private static bool IsReparsePoint(string path)
        {
            try
            {
                return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
            }
            catch { return false; }
        }

        private static void EnsureJunction(string link, string target, Result result)
        {
            try
            {
                if (Directory.Exists(link) || File.Exists(link))
                {
                    if (!IsReparsePoint(link))
                    {
                        result.Warnings.Add("ESE view entry is a real folder/file, left as-is: " + link);
                        return;
                    }
                    Directory.Delete(link, false); // removes the link only
                }
                var psi = new ProcessStartInfo("cmd.exe",
                    "/c mklink /J \"" + link + "\" \"" + target + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    p.WaitForExit(30000);
                    if (p.ExitCode != 0 || !Directory.Exists(link))
                    {
                        result.Warnings.Add("junction failed: " + link + " -> " + target +
                            " (" + p.StandardError.ReadToEnd().Trim() + ")");
                        return;
                    }
                }
                result.JunctionsCreated++;
            }
            catch (Exception e) { result.Warnings.Add("junction " + link + ": " + e.Message); }
        }

        private static void RemoveStaleJunctions(string dst, HashSet<string> wanted, Result result)
        {
            try
            {
                foreach (string entry in Directory.GetFileSystemEntries(dst))
                {
                    string name = Path.GetFileName(entry);
                    if (wanted.Contains(name)) continue;
                    if (name.Equals("box.def", StringComparison.OrdinalIgnoreCase)) continue;
                    if (IsReparsePoint(entry))
                    {
                        try { Directory.Delete(entry, false); }
                        catch (Exception e) { result.Warnings.Add("stale junction " + entry + ": " + e.Message); }
                    }
                    // Real files/folders in the view are never deleted.
                }
            }
            catch (Exception e) { result.Warnings.Add("stale junction scan: " + e.Message); }
        }

        private static void CopyIfChanged(string src, string dst)
        {
            try
            {
                var s = new FileInfo(src);
                var d = new FileInfo(dst);
                if (!d.Exists || d.Length != s.Length ||
                    d.LastWriteTimeUtc != s.LastWriteTimeUtc)
                {
                    File.Copy(src, dst, true);
                    File.SetLastWriteTimeUtc(dst, s.LastWriteTimeUtc);
                }
            }
            catch (Exception e) { Trace.TraceWarning("box.def copy failed: " + e.Message); }
        }

        // ---- box.def (Japanese form, only when missing) ----
        private static readonly Dictionary<string, string> GenreNames =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "01 Pop", "ポップス" },
                { "02 Anime", "アニメ" },
                { "03 Vocaloid", "ボーカロイド" },
                { "04 Children and Folk", "キッズ" },
                { "05 Variety", "バラエティ" },
                { "06 Classical", "クラシック" },
                { "07 Game Music", "ゲームミュージック" },
                { "09 Namco Original", "ナムコオリジナル" },
            };

        private static void EnsureGenreBoxDef(string genreDir, string name, Result result)
        {
            string box = Path.Combine(genreDir, "box.def");
            if (File.Exists(box)) return; // existing form is preserved
            try
            {
                string jp;
                if (!GenreNames.TryGetValue(name, out jp))
                {
                    jp = name;
                    int sp = jp.IndexOf(' ');
                    if (sp > 0)
                    {
                        int n;
                        if (int.TryParse(jp.Substring(0, sp), out n))
                            jp = jp.Substring(sp + 1);
                    }
                }
                WriteBoxDef(box, jp, jp, RepresentativeTitles(genreDir, 4));
                result.BoxDefCreated++;
            }
            catch (Exception e) { result.Warnings.Add("box.def " + box + ": " + e.Message); }
        }

        private static List<string> RepresentativeTitles(string genreDir, int max)
        {
            var titles = new List<string>();
            try
            {
                foreach (string tja in Directory.GetFiles(genreDir, "*.tja", SearchOption.AllDirectories))
                {
                    if (titles.Count >= max) break;
                    try
                    {
                        foreach (string line in File.ReadAllLines(tja, DetectEncoding(tja)))
                        {
                            string t = line.Trim();
                            if (t.StartsWith("#START", StringComparison.OrdinalIgnoreCase)) break;
                            if (t.StartsWith("TITLE:", StringComparison.OrdinalIgnoreCase))
                            {
                                string title = t.Substring(6).Trim();
                                if (title.Length > 0 && !titles.Contains(title))
                                    titles.Add(title);
                                break;
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return titles;
        }

        private static void WriteBoxDef(string path, string title, string genre, List<string> titles)
        {
            var sb = new StringBuilder();
            sb.Append("#TITLE:").Append(title).Append("\r\n");
            sb.Append("#GENRE:").Append(genre).Append("\r\n");
            if (titles != null && titles.Count > 0)
            {
                sb.Append("#EXPLANATION:▼あそべる曲▼\\n");
                for (int i = 0; i < titles.Count; i++)
                {
                    if (i == 2) sb.Append("\\n");
                    sb.Append(titles[i]);
                    sb.Append(i == titles.Count - 1 ? " など" : "、");
                }
                sb.Append("\r\n");
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
        }

        // ---- State / log ----
        private static string StatePath
        {
            get { return Path.Combine(StateDir, "ese-sync-state.tsv"); }
        }

        private static DateTime? ReadLastSyncUtc()
        {
            try
            {
                if (!File.Exists(StatePath)) return null;
                foreach (string line in File.ReadLines(StatePath, Encoding.UTF8))
                {
                    if (line.StartsWith("#lastSyncUtc="))
                    {
                        DateTime dt;
                        if (DateTime.TryParse(line.Substring(13),
                                System.Globalization.CultureInfo.InvariantCulture,
                                System.Globalization.DateTimeStyles.RoundtripKind, out dt))
                            return dt.ToUniversalTime();
                    }
                    if (!line.StartsWith("#")) break;
                }
            }
            catch { }
            return null;
        }

        private static Dictionary<string, string> ReadState()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(StatePath)) return map;
                foreach (string line in File.ReadLines(StatePath, Encoding.UTF8))
                {
                    if (line.Length == 0 || line[0] == '#') continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length == 3) map[parts[0]] = parts[1] + "|" + parts[2];
                }
            }
            catch (Exception e) { Trace.TraceWarning("ESE sync state read failed: " + e.Message); }
            return map;
        }

        private static void WriteState(Dictionary<string, string> manifest)
        {
            var sb = new StringBuilder();
            sb.Append("# CowTaiko ESE sync state (relative path, size, mtime ticks)\r\n");
            sb.Append("#lastSyncUtc=").Append(DateTime.UtcNow.ToString("o")).Append("\r\n");
            var keys = new List<string>(manifest.Keys);
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string key in keys)
            {
                string[] v = manifest[key].Split('|');
                sb.Append(key).Append('\t').Append(v[0]).Append('\t').Append(v[1]).Append("\r\n");
            }
            File.WriteAllText(StatePath, sb.ToString(), new UTF8Encoding(true));
        }

        private static string AppendLog(Result r)
        {
            string log = Path.Combine(StateDir, "ese-sync.log");
            try
            {
                var sb = new StringBuilder();
                sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append(' ')
                  .Append(r.Summary()).Append("\r\n");
                sb.Append("  source=").Append(r.Source).Append(" dest=").Append(r.Dest).Append("\r\n");
                int shown = 0;
                foreach (string song in r.NewSongs)
                {
                    if (shown++ >= 50) { sb.Append("  ... (more new songs)\r\n"); break; }
                    sb.Append("  new: ").Append(song).Append("\r\n");
                }
                foreach (string w in r.Warnings)
                    sb.Append("  warning: ").Append(w).Append("\r\n");
                File.AppendAllText(log, sb.ToString(), new UTF8Encoding(true));
            }
            catch (Exception e) { Trace.TraceWarning("ESE sync log failed: " + e.Message); }
            return log;
        }
    }
}
