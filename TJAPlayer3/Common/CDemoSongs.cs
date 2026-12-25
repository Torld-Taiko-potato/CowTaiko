using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;

namespace TJAPlayer3.Common
{
    // DonkatsuBeat: attract-demo song list, specified by JSON.
    //
    // The demo only plays songs listed in
    //   <exe dir>\DonkatsuBeat\demo-songs.json
    // If that file does not exist (or lists no usable songs), the demo
    // screen shows no song cards and plays no preview at all. Deleting
    // the JSON is therefore the way to silence the demo.
    //
    // Format (a bare JSON array of songs is also accepted).
    // Folder specification is the main form: every .tja under the
    // folder (searched recursively) becomes a demo candidate and the
    // demo plays them in shuffled (random) order.
    // {
    //   "secondsPerSong": 12,
    //   "folders": [
    //     "F:\\songs\\創作譜面（ワイ）"
    //   ],
    //   "songs": [
    //     "F:\\songs\\Habit\\Habit.tja",
    //     { "path": "relative\\song.tja" },
    //     { "folder": "F:\\songs\\ジャンルフォルダ" },
    //     { "path": "F:\\songs\\X\\X.tja", "title": "表示名",
    //       "genre": "バラエティ", "demoStart": 42.5 },
    //     { "title": "曲名だけでも可（曲リストから探す）" }
    //   ]
    // }
    // A single "folder": "..." string is also accepted, and a bare
    // folder path inside "songs" expands the same way. Relative paths
    // are resolved against the JSON file's folder. No folders/songs,
    // or folders containing no .tja, means the demo stays silent.
    // Title / genre /
    // audio file / DEMOSTART are read from the .tja header unless the
    // JSON entry overrides them ("audio" overrides the WAVE file,
    // "demoStart" is in seconds, "demoStartMs" in milliseconds).
    // "enabled": false also silences the demo.
    public sealed class CDemoSong
    {
        public string Title;
        public string Subtitle;
        public string Genre;
        public string ChartPath;
        public string AudioPath;
        public long DemoStartMs;
    }

    public sealed class CDemoSongSet
    {
        public readonly List<CDemoSong> Songs = new List<CDemoSong>();
        public double SecondsPerSong = 12.0;
        public string SourcePath;

        public bool HasSongs => Songs.Count > 0;

        public static string DefaultJsonPath =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                "DonkatsuBeat", "demo-songs.json");

        // titleResolver: optional lookup for title-only entries; returns
        // a filled CDemoSong or null. May be null.
        public static CDemoSongSet Load(Func<string, CDemoSong> titleResolver)
        {
            var set = new CDemoSongSet { SourcePath = DefaultJsonPath };
            try
            {
                if (!File.Exists(set.SourcePath))
                    return set; // no JSON -> no demo songs, by design

                var root = JToken.Parse(File.ReadAllText(set.SourcePath,
                    Encoding.UTF8));
                JArray songs = null;
                var obj = root as JObject;
                if (obj != null)
                {
                    var enabled = obj["enabled"];
                    if (enabled != null && enabled.Type == JTokenType.Boolean
                        && !enabled.Value<bool>())
                        return set;
                    double sec;
                    if (TryGetDouble(obj, "secondsPerSong", out sec)
                        || TryGetDouble(obj, "seconds", out sec))
                        set.SecondsPerSong = Math.Max(3.0, Math.Min(60.0, sec));
                    songs = obj["songs"] as JArray;
                }
                else
                {
                    songs = root as JArray;
                }

                string jsonDir = Path.GetDirectoryName(
                    Path.GetFullPath(set.SourcePath));
                var seen = new HashSet<string>(
                    StringComparer.OrdinalIgnoreCase);
                Action<CDemoSong> add = song =>
                {
                    if (song == null || string.IsNullOrEmpty(song.Title))
                        return;
                    // Folder expansion and per-song entries may
                    // overlap; keep each chart once.
                    string key = song.ChartPath
                        ?? ("title:" + song.Title);
                    if (seen.Add(key)) set.Songs.Add(song);
                };

                // Folder specification (main form):
                // "folders": [...] and/or a single "folder": "...".
                if (obj != null)
                {
                    var folders = obj["folders"] as JArray;
                    if (folders != null)
                        foreach (var entry in folders)
                            foreach (var song in ResolveFolderEntry(
                                entry, jsonDir))
                                add(song);
                    string folder = GetString(obj, "folder");
                    if (folder != null)
                        foreach (var song in ExpandFolder(folder,
                            jsonDir, null))
                            add(song);
                }
                if (songs != null)
                {
                    foreach (var entry in songs)
                    {
                        // A folder inside "songs" expands
                        // recursively too.
                        var expanded = ResolveFolderEntry(entry,
                            jsonDir);
                        if (expanded.Count > 0)
                        {
                            foreach (var song in expanded) add(song);
                            continue;
                        }
                        add(ResolveEntry(entry, jsonDir,
                            titleResolver));
                    }
                }
            }
            catch (Exception e)
            {
                // Broken JSON must not crash the demo; it just stays silent.
                Trace.TraceError("demo-songs.json の読み込みに失敗しました。");
                Trace.TraceError(e.ToString());
                set.Songs.Clear();
            }
            return set;
        }

        // Returns the songs under a folder entry, or an empty list
        // when the entry is not a folder specification. Accepts a
        // bare folder path string and { "folder": "..." } /
        // { "path": "<folder>" } objects. An optional "genre" in the
        // object overrides the genre of every expanded song.
        private static List<CDemoSong> ResolveFolderEntry(JToken entry,
            string jsonDir)
        {
            var result = new List<CDemoSong>();
            string folder = null, genre = null;
            var text = entry as JValue;
            var obj = entry as JObject;
            if (text != null && text.Type == JTokenType.String)
            {
                string candidate = text.Value<string>();
                if (!string.IsNullOrWhiteSpace(candidate)
                    && !candidate.Trim().EndsWith(".tja",
                        StringComparison.OrdinalIgnoreCase))
                {
                    string resolved = ResolvePath(candidate.Trim(),
                        jsonDir, null);
                    if (resolved != null && Directory.Exists(resolved))
                        folder = candidate;
                }
            }
            else if (obj != null)
            {
                folder = GetString(obj, "folder");
                genre = GetString(obj, "genre");
                if (folder == null)
                {
                    string path = GetString(obj, "path");
                    if (path != null)
                    {
                        string resolved = ResolvePath(path, jsonDir, null);
                        if (resolved != null
                            && Directory.Exists(resolved))
                            folder = path;
                    }
                }
            }
            if (folder == null) return result;
            return ExpandFolder(folder, jsonDir, genre);
        }

        // Every .tja under the folder, searched recursively. Missing
        // or empty folders simply yield no songs (silent demo).
        private static List<CDemoSong> ExpandFolder(string folder,
            string jsonDir, string genreOverride)
        {
            var result = new List<CDemoSong>();
            try
            {
                string resolved = ResolvePath(folder.Trim(), jsonDir,
                    null);
                if (resolved == null || !Directory.Exists(resolved))
                    return result;
                var tjas = new List<string>();
                CollectCharts(resolved, tjas, 0);
                tjas.Sort(StringComparer.OrdinalIgnoreCase);
                foreach (var tja in tjas)
                {
                    var song = ReadChartHeader(tja);
                    if (song == null
                        || string.IsNullOrEmpty(song.Title))
                        continue;
                    if (!string.IsNullOrEmpty(genreOverride))
                        song.Genre = genreOverride;
                    result.Add(song);
                }
            }
            catch (Exception e)
            {
                Trace.TraceError(e.ToString());
            }
            return result;
        }

        private static void CollectCharts(string dir,
            List<string> tjas, int depth)
        {
            if (depth > 12 || tjas.Count >= 2000) return;
            try
            {
                tjas.AddRange(Directory.GetFiles(dir, "*.tja",
                    SearchOption.TopDirectoryOnly));
            }
            catch { }
            string[] subdirs;
            try { subdirs = Directory.GetDirectories(dir); }
            catch { return; }
            Array.Sort(subdirs, StringComparer.OrdinalIgnoreCase);
            foreach (var sub in subdirs)
                CollectCharts(sub, tjas, depth + 1);
        }

        private static CDemoSong ResolveEntry(JToken entry, string jsonDir,
            Func<string, CDemoSong> titleResolver)
        {
            string path = null, title = null, genre = null, audio = null;
            double demoStartSec = -1;
            var text = entry as JValue;
            var obj = entry as JObject;
            if (text != null && text.Type == JTokenType.String)
            {
                path = text.Value<string>();
            }
            else if (obj != null)
            {
                path = GetString(obj, "path") ?? GetString(obj, "tja")
                    ?? GetString(obj, "chart");
                title = GetString(obj, "title");
                genre = GetString(obj, "genre");
                audio = GetString(obj, "audio") ?? GetString(obj, "wave");
                double v;
                if (TryGetDouble(obj, "demoStart", out v)) demoStartSec = v;
                else if (TryGetDouble(obj, "demoStartMs", out v))
                    demoStartSec = v / 1000.0;
            }
            else
            {
                return null;
            }

            CDemoSong song = null;
            string chartPath = ResolveChartPath(path, jsonDir);
            if (chartPath != null)
            {
                song = ReadChartHeader(chartPath);
            }
            else if (!string.IsNullOrEmpty(title) && titleResolver != null)
            {
                song = titleResolver(title);
            }
            else if (!string.IsNullOrEmpty(path) && titleResolver != null
                && !path.EndsWith(".tja", StringComparison.OrdinalIgnoreCase))
            {
                // A bare string that is not a path is treated as a title.
                song = titleResolver(path);
            }
            if (song == null) return null;

            if (!string.IsNullOrEmpty(title)) song.Title = title;
            if (!string.IsNullOrEmpty(genre)) song.Genre = genre;
            if (!string.IsNullOrEmpty(audio))
            {
                string audioPath = ResolvePath(audio, jsonDir,
                    song.ChartPath != null
                        ? Path.GetDirectoryName(song.ChartPath) : null);
                if (audioPath != null && File.Exists(audioPath))
                    song.AudioPath = audioPath;
            }
            if (demoStartSec >= 0)
                song.DemoStartMs = (long)Math.Round(demoStartSec * 1000.0);
            return song;
        }

        private static string ResolveChartPath(string path, string jsonDir)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            string resolved = ResolvePath(path.Trim(), jsonDir, null);
            if (resolved == null) return null;
            if (File.Exists(resolved)) return resolved;
            if (Directory.Exists(resolved))
            {
                var tjas = Directory.GetFiles(resolved, "*.tja",
                    SearchOption.TopDirectoryOnly);
                Array.Sort(tjas, StringComparer.OrdinalIgnoreCase);
                if (tjas.Length > 0) return tjas[0];
            }
            return null;
        }

        private static string ResolvePath(string path, string baseDir,
            string altBaseDir)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            path = path.Trim();
            if (Path.IsPathRooted(path)) return path;
            string combined = Path.Combine(baseDir ?? string.Empty, path);
            if (File.Exists(combined) || Directory.Exists(combined))
                return combined;
            if (!string.IsNullOrEmpty(altBaseDir))
            {
                string alt = Path.Combine(altBaseDir, path);
                if (File.Exists(alt) || Directory.Exists(alt)) return alt;
            }
            return combined;
        }

        // Minimal .tja header reader (TITLE/SUBTITLE/GENRE/WAVE/DEMOSTART).
        // Stops at #START so big charts stay cheap to scan.
        public static CDemoSong ReadChartHeader(string chartPath)
        {
            var song = new CDemoSong { ChartPath = chartPath };
            string wave = null;
            try
            {
                string text = DecodeText(File.ReadAllBytes(chartPath));
                foreach (var rawLine in text.Split('\n'))
                {
                    string line = rawLine.Trim().TrimEnd('\r');
                    if (line.StartsWith("#START",
                        StringComparison.OrdinalIgnoreCase))
                        break;
                    int colon = line.IndexOf(':');
                    if (colon <= 0) continue;
                    string key = line.Substring(0, colon).Trim()
                        .ToUpperInvariant();
                    string value = line.Substring(colon + 1).Trim();
                    switch (key)
                    {
                        case "TITLE":
                            if (string.IsNullOrEmpty(song.Title))
                                song.Title = value;
                            break;
                        case "SUBTITLE":
                            if (string.IsNullOrEmpty(song.Subtitle))
                                song.Subtitle = value.TrimStart('-', ' ');
                            break;
                        case "GENRE":
                            if (string.IsNullOrEmpty(song.Genre))
                                song.Genre = value;
                            break;
                        case "WAVE":
                            if (wave == null) wave = value;
                            break;
                        case "DEMOSTART":
                            double sec;
                            if (double.TryParse(value,
                                NumberStyles.Float,
                                CultureInfo.InvariantCulture, out sec)
                                && sec > 0)
                                song.DemoStartMs =
                                    (long)Math.Round(sec * 1000.0);
                            break;
                    }
                }
            }
            catch (Exception e)
            {
                Trace.TraceError(e.ToString());
                return null;
            }

            string dir = Path.GetDirectoryName(chartPath);
            if (string.IsNullOrEmpty(song.Title))
                song.Title = Path.GetFileNameWithoutExtension(chartPath);
            if (string.IsNullOrEmpty(song.Genre))
                song.Genre = GenreFromFolder(dir);
            if (!string.IsNullOrEmpty(wave))
            {
                string audioPath = Path.IsPathRooted(wave)
                    ? wave : Path.Combine(dir, wave);
                if (File.Exists(audioPath)) song.AudioPath = audioPath;
            }
            if (song.AudioPath == null)
                song.AudioPath = FindSiblingAudio(dir,
                    Path.GetFileNameWithoutExtension(chartPath));
            return song;
        }

        private static string FindSiblingAudio(string dir, string baseName)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                return null;
            foreach (var ext in new[] { ".ogg", ".mp3", ".wav", ".flac" })
            {
                string candidate = Path.Combine(dir, baseName + ext);
                if (File.Exists(candidate)) return candidate;
            }
            // Single audio file in the folder is unambiguous.
            var audios = new List<string>();
            foreach (var ext in new[] { "*.ogg", "*.mp3", "*.wav" })
                audios.AddRange(Directory.GetFiles(dir, ext,
                    SearchOption.TopDirectoryOnly));
            return audios.Count == 1 ? audios[0] : null;
        }

        private static string GenreFromFolder(string chartDir)
        {
            try
            {
                var parent = Directory.GetParent(chartDir ?? string.Empty);
                if (parent == null) return "";
                string name = parent.Name;
                switch (name)
                {
                    case "01.Pops": return "ポップス";
                    case "02.Kids": return "キッズ";
                    case "03.Anime": return "アニメ";
                    case "04.Vocaloid": return "ボーカロイド";
                    case "05.GameMusic": return "ゲームミュージック";
                    case "06.Variety": return "バラエティ";
                    case "07.Classic": return "クラシック";
                    case "08.NamcoOriginal": return "ナムコオリジナル";
                    case "09.CustomSongs": return "創作譜面";
                    default: return "";
                }
            }
            catch { return ""; }
        }

        private static string DecodeText(byte[] bytes)
        {
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB
                && bytes[2] == 0xBF)
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            try
            {
                return new UTF8Encoding(false, true).GetString(bytes);
            }
            catch
            {
                return Encoding.GetEncoding(932).GetString(bytes);
            }
        }

        private static string GetString(JObject obj, string name)
        {
            var token = obj[name];
            if (token == null || token.Type != JTokenType.String) return null;
            string value = token.Value<string>();
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        private static bool TryGetDouble(JObject obj, string name,
            out double value)
        {
            value = 0;
            var token = obj[name];
            if (token == null) return false;
            if (token.Type == JTokenType.Float
                || token.Type == JTokenType.Integer)
            {
                value = token.Value<double>();
                return true;
            }
            return token.Type == JTokenType.String
                && double.TryParse(token.Value<string>(),
                    NumberStyles.Float, CultureInfo.InvariantCulture,
                    out value);
        }
    }
}
