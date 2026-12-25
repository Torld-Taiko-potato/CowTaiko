
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace TJAPlayer3.Common
{
    // DonkatsuBeat: dan-i dojo data (dan.json) reader + condition judge.
    // Format follows the dan.json layout used by the user's creative dan set
    // (title/danIndex/danSongs/conditionGauge/conditions). Read-only.
    public sealed class CDanSong
    {
        [JsonProperty("path")] public string Path { get; set; }
        [JsonProperty("difficulty")] public int Difficulty { get; set; }
        [JsonProperty("genre")] public string Genre { get; set; }
        [JsonProperty("branchLock")] public string BranchLock { get; set; }
        [JsonProperty("isHidden")] public bool IsHidden { get; set; }
    }

    public sealed class CDanThreshold
    {
        [JsonProperty("red")] public double Red { get; set; }
        [JsonProperty("gold")] public double Gold { get; set; }
    }

    public sealed class CDanCondition
    {
        [JsonProperty("type")] public string Type { get; set; }
        [JsonProperty("threshold")] public List<CDanThreshold> Threshold { get; set; } = new List<CDanThreshold>();
    }

    public sealed class CDanData
    {
        [JsonProperty("title")] public string Title { get; set; }
        [JsonProperty("danIndex")] public int DanIndex { get; set; }
        [JsonProperty("danMiniPlateText")] public string DanMiniPlateText { get; set; }
        [JsonProperty("danSongs")] public List<CDanSong> DanSongs { get; set; } = new List<CDanSong>();
        [JsonProperty("conditionGauge")] public CDanThreshold ConditionGauge { get; set; }
        [JsonProperty("conditions")] public List<CDanCondition> Conditions { get; set; } = new List<CDanCondition>();

        public string DirectoryPath { get; private set; }

        public static CDanData Load(string danJsonPath)
        {
            var json = File.ReadAllText(danJsonPath);
            var data = JsonConvert.DeserializeObject<CDanData>(json);
            if (data != null) data.DirectoryPath = Path.GetDirectoryName(Path.GetFullPath(danJsonPath));
            return data;
        }

        public string ResolveSongPath(CDanSong song) =>
            song == null || string.IsNullOrEmpty(song.Path) ? null
            : Path.IsPathRooted(song.Path) ? song.Path
            : Path.Combine(DirectoryPath ?? string.Empty, song.Path);

        // Judge one condition value. Great/Good/Roll/Score: higher is better.
        // Miss/Bad: lower is better. Returns 2=gold, 1=red, 0=fail.
        public static int Judge(string type, double value, CDanThreshold t)
        {
            if (t == null) return 0;
            bool lowerBetter = string.Equals(type, "Miss", StringComparison.OrdinalIgnoreCase)
                || string.Equals(type, "Bad", StringComparison.OrdinalIgnoreCase);
            if (lowerBetter)
                return value <= t.Gold ? 2 : value <= t.Red ? 1 : 0;
            return value >= t.Gold ? 2 : value >= t.Red ? 1 : 0;
        }

        // Overall: worst condition decides. values keyed by condition type.
        public int JudgeAll(IDictionary<string, double> values, double gaugePercent)
        {
            int result = Judge("Gauge", gaugePercent, ConditionGauge);
            foreach (var c in Conditions)
            {
                if (c.Threshold == null || c.Threshold.Count == 0) continue;
                double v;
                if (!values.TryGetValue(c.Type, out v)) continue;
                result = Math.Min(result, Judge(c.Type, v, c.Threshold[0]));
            }
            return result;
        }
    }

    // DonkatsuBeat: 3-song dan session state (foundation).
    // Start() begins, RecordResult() is called from the result stage after
    // each song, FinalJudge is set when all songs are done.
    // Auto-advancing to the next song chart is not wired yet (needs the
    // song-select / loading flow); NextSongPath exposes what to play next.
    public sealed class CDanSession
    {
        public static CDanSession Current { get; private set; }
        public CDanData Data { get; private set; }
        public int Index { get; private set; }
        public int FinalJudge { get; private set; } = -1; // 2 gold, 1 red, 0 fail
        private readonly Dictionary<string, double> totals = new Dictionary<string, double>();
        private double gaugeSum;

        public bool IsFinished => Data == null || Index >= Data.DanSongs.Count;
        public string NextSongPath => IsFinished ? null : Data.ResolveSongPath(Data.DanSongs[Index]);
        public string ProgressText => Data == null ? "" :
            $"{Data.DanMiniPlateText} {Math.Min(Index + 1, Data.DanSongs.Count)}/{Data.DanSongs.Count}";

        public static CDanSession Start(CDanData data)
        {
            Current = data == null ? null : new CDanSession { Data = data };
            return Current;
        }

        public static void Abort() { Current = null; }

        public void RecordResult(IDictionary<string, double> values, double gaugePercent)
        {
            if (IsFinished) return;
            if (values != null)
                foreach (var kv in values)
                {
                    double cur;
                    totals.TryGetValue(kv.Key, out cur);
                    totals[kv.Key] = cur + kv.Value;
                }
            gaugeSum += gaugePercent;
            Index++;
            if (IsFinished)
            {
                double avgGauge = Data.DanSongs.Count > 0 ? gaugeSum / Data.DanSongs.Count : 0;
                FinalJudge = Data.JudgeAll(totals, avgGauge);
            }
        }
    }

}
