using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Newtonsoft.Json;

namespace TJAPlayer3.Common
{
    // CowTaiko: local player data for the official-charts mode.
    // Stored at <exe dir>\DonkatsuBeat\player-data.json (local only;
    // unlock state is deliberately not kept in the charts repository).
    // Unlock conditions per official chart (JSON, see COfficialChart):
    //   clear     - clear a named chart
    //   fullcombo - full-combo a named chart
    //   dan       - pass a named dan (red or gold)
    //   coin      - buy with Cow coins
    //   date      - playable during a date / event period
    public sealed class CPlayerData
    {
        [JsonProperty("cowCoins")] public int CowCoins { get; set; }
        [JsonProperty("unlockedSongs")] public List<string> UnlockedSongs { get; set; } = new List<string>();
        [JsonProperty("clearedSongs")] public List<string> ClearedSongs { get; set; } = new List<string>();
        [JsonProperty("fullComboSongs")] public List<string> FullComboSongs { get; set; } = new List<string>();
        // dan title -> best judge (1 = red, 2 = gold)
        [JsonProperty("danClears")] public Dictionary<string, int> DanClears { get; set; } = new Dictionary<string, int>();
        [JsonProperty("titles")] public List<string> Titles { get; set; } = new List<string>();

        private static CPlayerData instance;
        public static CPlayerData Instance
        {
            get { if (instance == null) instance = Load(); return instance; }
        }

        public static string FilePath =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DonkatsuBeat", "player-data.json");

        public static CPlayerData Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var d = JsonConvert.DeserializeObject<CPlayerData>(File.ReadAllText(FilePath));
                    if (d != null) return d;
                }
            }
            catch (Exception e) { Trace.TraceWarning("player-data load failed: " + e.Message); }
            return new CPlayerData();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, JsonConvert.SerializeObject(this, Formatting.Indented));
            }
            catch (Exception e) { Trace.TraceWarning("player-data save failed: " + e.Message); }
        }

        private static void AddUnique(List<string> list, string value)
        {
            if (!string.IsNullOrEmpty(value) && !list.Contains(value)) list.Add(value);
        }

        public void RecordClear(string chartKey, bool fullCombo, int coins)
        {
            AddUnique(ClearedSongs, chartKey);
            if (fullCombo) AddUnique(FullComboSongs, chartKey);
            if (coins > 0) CowCoins += coins;
            Save();
        }

        public void RecordDan(string danTitle, int judge)
        {
            if (string.IsNullOrEmpty(danTitle) || judge <= 0) return;
            int cur;
            if (!DanClears.TryGetValue(danTitle, out cur) || judge > cur)
                DanClears[danTitle] = judge;
            AddUnique(Titles, danTitle + (judge >= 2 ? " 金合格" : " 合格"));
            Save();
        }

        public bool TryPurchase(COfficialChart chart)
        {
            if (chart == null || chart.Unlock == null) return false;
            if (UnlockedSongs.Contains(chart.Id)) return true;
            if (CowCoins < chart.Unlock.Price) return false;
            CowCoins -= chart.Unlock.Price;
            AddUnique(UnlockedSongs, chart.Id);
            Save();
            return true;
        }
    }

    public sealed class CUnlockCondition
    {
        // clear / fullcombo / dan / coin / date (empty = always open)
        [JsonProperty("type")] public string Type { get; set; }
        // clear/fullcombo: chart title or id. dan: dan title.
        [JsonProperty("target")] public string Target { get; set; }
        // coin: price in Cow coins
        [JsonProperty("price")] public int Price { get; set; }
        // date: "yyyy-MM-dd" bounds, either may be omitted
        [JsonProperty("from")] public string From { get; set; }
        [JsonProperty("to")] public string To { get; set; }
    }

    public sealed class COfficialChart
    {
        [JsonProperty("id")] public string Id { get; set; }
        [JsonProperty("title")] public string Title { get; set; }
        // .tja path relative to the official folder (or absolute)
        [JsonProperty("path")] public string Path { get; set; }
        [JsonProperty("unlock")] public CUnlockCondition Unlock { get; set; }

        public bool IsUnlocked(CPlayerData data, DateTime now)
        {
            if (data != null && !string.IsNullOrEmpty(Id) && data.UnlockedSongs.Contains(Id))
                return true;
            var u = Unlock;
            if (u == null || string.IsNullOrEmpty(u.Type)) return true;
            if (data == null) return false;
            switch (u.Type.ToLowerInvariant())
            {
                case "clear":
                    return data.ClearedSongs.Contains(u.Target);
                case "fullcombo":
                    return data.FullComboSongs.Contains(u.Target);
                case "dan":
                    int judge;
                    return data.DanClears.TryGetValue(u.Target ?? "", out judge) && judge >= 1;
                case "coin":
                    return false; // opens via TryPurchase -> UnlockedSongs
                case "date":
                    DateTime from, to;
                    if (!string.IsNullOrEmpty(u.From)
                        && DateTime.TryParse(u.From, out from) && now.Date < from.Date) return false;
                    if (!string.IsNullOrEmpty(u.To)
                        && DateTime.TryParse(u.To, out to) && now.Date > to.Date) return false;
                    return true;
                default:
                    return true;
            }
        }
    }

    // Official chart metadata: <official folder>\unlock.json with
    // {"charts":[COfficialChart,...]}, plus optional per-chart
    // chart.json files anywhere under the folder (same shape, single
    // object). Charts without metadata are simply always open.
    public static class COfficialCharts
    {
        private sealed class UnlockFile
        {
            [JsonProperty("charts")] public List<COfficialChart> Charts { get; set; }
        }

        public static List<COfficialChart> Load(string officialFolder)
        {
            var list = new List<COfficialChart>();
            if (string.IsNullOrEmpty(officialFolder) || !Directory.Exists(officialFolder))
                return list;
            try
            {
                string unlockJson = Path.Combine(officialFolder, "unlock.json");
                if (File.Exists(unlockJson))
                {
                    var f = JsonConvert.DeserializeObject<UnlockFile>(File.ReadAllText(unlockJson));
                    if (f != null && f.Charts != null) list.AddRange(f.Charts);
                }
                foreach (string f in Directory.GetFiles(officialFolder, "chart.json", SearchOption.AllDirectories))
                {
                    try
                    {
                        var c = JsonConvert.DeserializeObject<COfficialChart>(File.ReadAllText(f));
                        if (c != null && !string.IsNullOrEmpty(c.Id)) list.Add(c);
                    }
                    catch (Exception e) { Trace.TraceWarning("chart.json load failed: " + f + " " + e.Message); }
                }
            }
            catch (Exception e) { Trace.TraceError(e.ToString()); }
            return list;
        }
    }
}
