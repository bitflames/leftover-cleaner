using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LeftoverCleaner
{
    /// <summary>Path, shortcut, and existence helpers. No personal folders are hardcoded.</summary>
    internal static class PathUtil
    {
        /// <summary>Expands environment variables and strips quotes so paths can be compared.</summary>
        public static string NormalizePath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return "";
            }
            try
            {
                string expanded = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
                if (expanded.StartsWith(@"\??\"))
                {
                    expanded = expanded.Substring(4);
                }
                return Path.GetFullPath(expanded).TrimEnd('\\');
            }
            catch
            {
                return path.Trim().Trim('"').TrimEnd('\\');
            }
        }

        /// <summary>Returns true when path is root or lies under root.</summary>
        public static bool PathEqualsOrUnder(string path, string root)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(root))
            {
                return false;
            }
            string a = NormalizePath(path);
            string b = NormalizePath(root);
            if (a.Length == 0 || b.Length == 0)
            {
                return false;
            }
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            return a.StartsWith(b + "\\", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>File paths use folder protection. Registry paths are compared as plain strings.</summary>
        public static bool IsProtectedEntry(string path, List<string> userProtected)
        {
            if (string.IsNullOrEmpty(path))
            {
                return true;
            }
            if (LooksLikeFilePath(path))
            {
                return IsProtected(path, userProtected);
            }
            if (userProtected == null)
            {
                return false;
            }
            for (int i = 0; i < userProtected.Count; i++)
            {
                string p = userProtected[i];
                if (string.IsNullOrEmpty(p))
                {
                    continue;
                }
                if (string.Equals(path, p, StringComparison.OrdinalIgnoreCase) ||
                    path.StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase) ||
                    path.StartsWith(p + " :: ", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool LooksLikeFilePath(string path)
        {
            string s = path.Trim().Trim('"');
            return s.Length >= 2 && s[1] == ':';
        }

        /// <summary>
        /// System roots and user protected paths cannot be deleted.
        /// A parent of a protected path is also blocked so the protected content is not removed with it.
        /// </summary>
        public static bool IsProtected(string path, List<string> userProtected)
        {
            if (string.IsNullOrEmpty(path))
            {
                return true;
            }
            string full = NormalizePath(path);
            string[] systemRoots = GetSystemProtectedRoots();
            for (int i = 0; i < systemRoots.Length; i++)
            {
                if (PathEqualsOrUnder(full, systemRoots[i]) || PathEqualsOrUnder(systemRoots[i], full))
                {
                    if (string.Equals(full, NormalizePath(systemRoots[i]), StringComparison.OrdinalIgnoreCase) ||
                        PathEqualsOrUnder(systemRoots[i], full))
                    {
                        return true;
                    }
                }
            }

            string windows = NormalizePath(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            if (PathEqualsOrUnder(full, windows))
            {
                return true;
            }

            if (userProtected != null)
            {
                for (int i = 0; i < userProtected.Count; i++)
                {
                    string p = userProtected[i];
                    if (PathEqualsOrUnder(full, p) || PathEqualsOrUnder(p, full))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public static string[] GetSystemProtectedRoots()
        {
            List<string> roots = new List<string>();
            AddIfPresent(roots, Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            AddIfPresent(roots, Environment.GetFolderPath(Environment.SpecialFolder.System));
            AddIfPresent(roots, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
            AddIfPresent(roots, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
            AddIfPresent(roots, Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
            AddIfPresent(roots, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            AddIfPresent(roots, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
            AddIfPresent(roots, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            AddIfPresent(roots, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            AddIfPresent(roots, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            AddIfPresent(roots, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"));
            string self = AppDomain.CurrentDomain.BaseDirectory;
            AddIfPresent(roots, self);
            return roots.ToArray();
        }

        /// <summary>Extracts the executable path from a command line. Spaces inside the path are allowed.</summary>
        public static string ExtractExecutable(string command)
        {
            if (string.IsNullOrEmpty(command))
            {
                return "";
            }
            string s = Environment.ExpandEnvironmentVariables(command.Trim());
            if (s.StartsWith("\""))
            {
                int end = s.IndexOf('"', 1);
                if (end > 1)
                {
                    return s.Substring(1, end - 1);
                }
            }
            string[] exts = new string[] { ".exe", ".dll", ".sys", ".ocx", ".node", ".bat", ".cmd", ".msi", ".cpl" };
            int best = -1;
            int bestLen = 0;
            for (int i = 0; i < exts.Length; i++)
            {
                int idx = s.IndexOf(exts[i], StringComparison.OrdinalIgnoreCase);
                if (idx >= 0 && (best < 0 || idx < best))
                {
                    best = idx;
                    bestLen = exts[i].Length;
                }
            }
            if (best >= 0)
            {
                return s.Substring(0, best + bestLen).Trim().Trim('"');
            }
            string[] parts = s.Split(new char[] { ' ' }, 2);
            return parts[0].Trim('"');
        }

        /// <summary>Guesses a software name from a path, skipping common folders such as Users and Program Files.</summary>
        public static string GuessSoftwareFromPath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return "";
            }
            try
            {
                string full = NormalizePath(path);
                string[] parts = full.Split('\\');
                string[] skip = new string[]
                {
                    "Users", "AppData", "Local", "Roaming", "LocalLow", "Programs", "Common",
                    "Program Files", "Program Files (x86)", "ProgramData", "Windows"
                };
                for (int i = 0; i < parts.Length; i++)
                {
                    string part = parts[i];
                    if (part.Length == 0 || part.EndsWith(":"))
                    {
                        continue;
                    }
                    if (string.Equals(part, Environment.UserName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    bool skipped = false;
                    for (int j = 0; j < skip.Length; j++)
                    {
                        if (string.Equals(part, skip[j], StringComparison.OrdinalIgnoreCase))
                        {
                            skipped = true;
                            break;
                        }
                    }
                    if (!skipped)
                    {
                        return part;
                    }
                }
            }
            catch
            {
            }
            return Path.GetFileName(path);
        }

        /// <summary>Reads the target of a .lnk file. Returns an empty string when parsing fails.</summary>
        public static string ResolveShortcut(string lnkPath)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null)
                {
                    return "";
                }
                object shell = Activator.CreateInstance(t);
                object shortcut = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                object target = shortcut.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, shortcut, null);
                if (target == null)
                {
                    return "";
                }
                return target.ToString();
            }
            catch
            {
                return "";
            }
        }

        /// <summary>Resolves SystemRoot and System32 relative paths to real locations under Windows.</summary>
        public static string ResolveWindowsPath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return "";
            }
            string expanded = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (expanded.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase))
            {
                expanded = Path.Combine(windows, expanded.Substring(12));
            }
            else if (expanded.StartsWith(@"SystemRoot\", StringComparison.OrdinalIgnoreCase))
            {
                expanded = Path.Combine(windows, expanded.Substring(11));
            }
            else if (expanded.StartsWith(@"\??\", StringComparison.OrdinalIgnoreCase))
            {
                expanded = expanded.Substring(4);
            }
            if (expanded.StartsWith(@"System32\", StringComparison.OrdinalIgnoreCase) ||
                expanded.StartsWith(@"SysWOW64\", StringComparison.OrdinalIgnoreCase) ||
                expanded.StartsWith(@"Sysnative\", StringComparison.OrdinalIgnoreCase))
            {
                expanded = Path.Combine(windows, expanded);
            }
            return expanded;
        }

        /// <summary>Treats a path as present when it exists or when access is denied, so protected files are not marked missing.</summary>
        public static bool FileExistsLoose(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }
            try
            {
                string expanded = ResolveWindowsPath(path);
                if (PathExistsOrDenied(expanded))
                {
                    return true;
                }
                if (!Path.IsPathRooted(expanded))
                {
                    string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                    string sys = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), expanded);
                    if (PathExistsOrDenied(sys))
                    {
                        return true;
                    }
                    string underWindows = Path.Combine(windows, expanded);
                    if (PathExistsOrDenied(underWindows))
                    {
                        return true;
                    }
                    string drivers = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", Path.GetFileName(expanded));
                    if (PathExistsOrDenied(drivers))
                    {
                        return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static bool PathExistsOrDenied(string path)
        {
            try
            {
                File.GetAttributes(path);
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void AddIfPresent(List<string> roots, string path)
        {
            if (!string.IsNullOrEmpty(path))
            {
                roots.Add(path);
            }
        }
    }

    /// <summary>Compares software names while ignoring spaces, punctuation, and case. CJK characters are kept.</summary>
    internal static class NameUtil
    {
        /// <summary>Keeps letters, digits, and CJK characters for containment checks.</summary>
        public static string Normalize(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "";
            }
            StringBuilder sb = new StringBuilder();
            string lower = name.ToLowerInvariant();
            for (int i = 0; i < lower.Length; i++)
            {
                char c = lower[i];
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c > 127)
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        /// <summary>Treats two names as the same software when they match, contain each other, or share enough tokens.</summary>
        public static bool NamesMatch(string a, string b)
        {
            string na = Normalize(a);
            string nb = Normalize(b);
            if (na.Length == 0 || nb.Length == 0)
            {
                return false;
            }
            if (na == nb)
            {
                return true;
            }
            int min = na.Length < nb.Length ? na.Length : nb.Length;
            if (min >= 4 && (na.IndexOf(nb, StringComparison.Ordinal) >= 0 || nb.IndexOf(na, StringComparison.Ordinal) >= 0))
            {
                return true;
            }
            return TokensOverlap(a, b);
        }

        public static bool TokensOverlap(string a, string b)
        {
            List<string> ta = SignificantTokens(a);
            List<string> tb = SignificantTokens(b);
            if (ta.Count == 0 || tb.Count == 0)
            {
                return false;
            }
            int overlap = 0;
            for (int i = 0; i < ta.Count; i++)
            {
                for (int j = 0; j < tb.Count; j++)
                {
                    if (ta[i] == tb[j])
                    {
                        overlap++;
                        break;
                    }
                }
            }
            if (ta.Count == 1 && tb.Count == 1)
            {
                return overlap == 1 && ta[0].Length >= 5;
            }
            return overlap >= 2;
        }

        private static List<string> SignificantTokens(string name)
        {
            List<string> tokens = new List<string>();
            if (string.IsNullOrEmpty(name))
            {
                return tokens;
            }
            StringBuilder current = new StringBuilder();
            string lower = name.ToLowerInvariant();
            for (int i = 0; i <= lower.Length; i++)
            {
                char c = i < lower.Length ? lower[i] : ' ';
                bool keep = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c > 127;
                if (keep)
                {
                    current.Append(c);
                }
                else if (current.Length > 0)
                {
                    string token = current.ToString();
                    current.Length = 0;
                    if (token.Length >= 4 || (token.Length >= 2 && token[0] > 127))
                    {
                        if (!tokens.Contains(token))
                        {
                            tokens.Add(token);
                        }
                    }
                }
            }
            return tokens;
        }
    }
}
