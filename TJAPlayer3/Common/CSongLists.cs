using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TJAPlayer3.Common
{
    // DonkatsuBeat: favorites / recent-played song lists (foundation layer).
    // Stored as plain text (one chart path per line) so it stays easy to inspect.
    public sealed class CSongLists
    {
        public const int MaxRecent = 10;
        private readonly string _favoritesPath;
        private readonly string _recentPath;
        private readonly List<string> _favorites = new List<string>();
        private readonly List<string> _recent = new List<string>();

        public IReadOnlyList<string> Favorites => _favorites;
        public IReadOnlyList<string> Recent => _recent;

        public CSongLists(string directory)
        {
            Directory.CreateDirectory(directory);
            _favoritesPath = Path.Combine(directory, "Favorites.txt");
            _recentPath = Path.Combine(directory, "Recent.txt");
            Load(_favoritesPath, _favorites);
            Load(_recentPath, _recent);
        }

        public bool IsFavorite(string chartPath) =>
            _favorites.Any(p => string.Equals(p, chartPath, StringComparison.OrdinalIgnoreCase));

        public bool ToggleFavorite(string chartPath)
        {
            if (string.IsNullOrWhiteSpace(chartPath)) return false;
            var existing = _favorites.FirstOrDefault(p => string.Equals(p, chartPath, StringComparison.OrdinalIgnoreCase));
            if (existing != null) _favorites.Remove(existing);
            else _favorites.Add(chartPath);
            Save(_favoritesPath, _favorites);
            return existing == null;
        }

        public void RecordPlayed(string chartPath)
        {
            if (string.IsNullOrWhiteSpace(chartPath)) return;
            _recent.RemoveAll(p => string.Equals(p, chartPath, StringComparison.OrdinalIgnoreCase));
            _recent.Insert(0, chartPath);
            while (_recent.Count > MaxRecent) _recent.RemoveAt(_recent.Count - 1);
            Save(_recentPath, _recent);
        }

        private static void Load(string path, List<string> target)
        {
            if (!File.Exists(path)) return;
            foreach (var line in File.ReadAllLines(path))
            {
                var v = line.Trim();
                if (v.Length > 0 && !target.Contains(v)) target.Add(v);
            }
        }

        private static void Save(string path, List<string> values) =>
            File.WriteAllLines(path, values);
    }
}
