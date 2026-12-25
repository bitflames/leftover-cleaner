using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LeftoverCleaner
{
    /// <summary>
    /// Stores user-defined protected paths. No personal folders are hardcoded.
    /// The file lives under the current user's AppData\Roaming\LeftoverCleaner\protected-paths.txt.
    /// </summary>
    internal sealed class SettingsStore
    {
        private readonly string _dir;
        private readonly string _protectFile;

        public SettingsStore()
        {
            _dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LeftoverCleaner");
            _protectFile = Path.Combine(_dir, "protected-paths.txt");
        }

        public string SettingsDirectory
        {
            get { return _dir; }
        }

        public List<string> LoadProtectedPaths()
        {
            List<string> list = new List<string>();
            if (!File.Exists(_protectFile))
            {
                return list;
            }
            string[] lines = File.ReadAllLines(_protectFile, Encoding.UTF8);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#"))
                {
                    continue;
                }
                if (!ContainsPath(list, line))
                {
                    list.Add(line);
                }
            }
            return list;
        }

        public void SaveProtectedPaths(List<string> paths)
        {
            Directory.CreateDirectory(_dir);
            List<string> lines = new List<string>();
            lines.Add(Lang.ProtectFileHeader);
            for (int i = 0; i < paths.Count; i++)
            {
                string p = paths[i].Trim();
                if (p.Length > 0)
                {
                    lines.Add(p);
                }
            }
            File.WriteAllLines(_protectFile, lines.ToArray(), Encoding.UTF8);
        }

        private static bool ContainsPath(List<string> list, string path)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], path, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
