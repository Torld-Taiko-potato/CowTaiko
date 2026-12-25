
using System;
using System.Collections.Generic;
using System.Linq;

namespace TJAPlayer3.Common
{
    // DonkatsuBeat: song search (title substring, case-insensitive).
    public static class CSongSearch
    {
        public static List<string> Filter(IEnumerable<string> titles, string query)
        {
            if (titles == null) return new List<string>();
            if (string.IsNullOrWhiteSpace(query)) return titles.ToList();
            var q = query.Trim();
            return titles.Where(t => t != null && t.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        }
    }
}
