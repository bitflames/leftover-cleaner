using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace LeftoverCleaner
{
    /// <summary>
    /// Generic scanner. Loads the installed-app list on this PC, then checks folders, registry, startup, and context menus.
    /// No personal folders are hardcoded, and the scan is not tied to software removed from one machine.
    /// </summary>
    internal sealed class Scanner
    {
        private readonly List<string> _protectedPaths;
        private readonly List<InstalledApp> _apps = new List<InstalledApp>();
        private readonly List<string> _installedTokens = new List<string>();
        private readonly List<string> _installLocations = new List<string>();
        private readonly List<string> _inUsePaths = new List<string>();
        private readonly List<string> _runningPaths = new List<string>();
        private readonly HashSet<string> _seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public Scanner(List<string> protectedPaths)
        {
            _protectedPaths = protectedPaths ?? new List<string>();
        }

        public List<InstalledApp> InstalledApps
        {
            get { return _apps; }
        }

        /// <summary>Scans the four leftover categories in order and reports progress text plus percent.</summary>
        public List<Finding> Scan(Action<string> progress, Action<int> percent)
        {
            List<Finding> findings = new List<Finding>();
            Report(progress, percent, Lang.ScanLoadApps, 5);
            LoadInstalledApps();
            LoadInUsePaths();
            LoadRunningPaths();

            Report(progress, percent, Lang.ScanFiles, 25);
            ScanFileRoots(findings);

            Report(progress, percent, Lang.ScanRegistry, 50);
            ScanRegistryLeftovers(findings);

            Report(progress, percent, Lang.ScanStartup, 75);
            ScanStartup(findings);

            Report(progress, percent, Lang.ScanMenus, 90);
            ScanContextMenus(findings);

            Report(progress, percent, Lang.ScanDone, 100);
            return findings;
        }

        /// <summary>Reads the 64-bit, 32-bit, and current-user uninstall lists.</summary>
        private void LoadInstalledApps()
        {
            _apps.Clear();
            _installedTokens.Clear();
            _installLocations.Clear();
            ReadUninstallHive(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            ReadUninstallHive(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall");
            ReadUninstallHive(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");

            for (int i = 0; i < _apps.Count; i++)
            {
                InstalledApp app = _apps[i];
                AddToken(app.DisplayName);
                AddToken(app.Publisher);
                if (!string.IsNullOrEmpty(app.InstallLocation))
                {
                    string loc = PathUtil.NormalizePath(app.InstallLocation);
                    if (loc.Length > 0)
                    {
                        _installLocations.Add(loc);
                        AddToken(Path.GetFileName(loc));
                    }
                }
                AddToken(Path.GetFileNameWithoutExtension(PathUtil.ExtractExecutable(app.DisplayIcon)));
                AddToken(Path.GetFileNameWithoutExtension(PathUtil.ExtractExecutable(app.UninstallString)));
            }
        }

        private void ReadUninstallHive(RegistryKey root, string sub)
        {
            RegistryKey key = null;
            try
            {
                key = root.OpenSubKey(sub);
                if (key == null)
                {
                    return;
                }
                string[] names = key.GetSubKeyNames();
                for (int i = 0; i < names.Length; i++)
                {
                    RegistryKey item = null;
                    try
                    {
                        item = key.OpenSubKey(names[i]);
                        if (item == null)
                        {
                            continue;
                        }
                        string display = GetString(item, "DisplayName");
                        if (string.IsNullOrEmpty(display))
                        {
                            continue;
                        }
                        object system = item.GetValue("SystemComponent");
                        if (system != null && Convert.ToInt32(system) == 1)
                        {
                            continue;
                        }
                        InstalledApp app = new InstalledApp();
                        app.DisplayName = display;
                        app.Publisher = GetString(item, "Publisher");
                        app.InstallLocation = GetString(item, "InstallLocation").Trim().Trim('"');
                        app.UninstallString = GetString(item, "UninstallString");
                        app.DisplayIcon = GetString(item, "DisplayIcon");
                        if (string.IsNullOrEmpty(app.InstallLocation))
                        {
                            app.InstallLocation = InferInstallLocation(app.DisplayIcon, app.UninstallString);
                        }
                        _apps.Add(app);
                    }
                    catch
                    {
                    }
                    finally
                    {
                        if (item != null) item.Close();
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (key != null) key.Close();
            }
        }

        /// <summary>
        /// Collects program locations that are still in use even when they are missing from the uninstall list.
        /// Includes PATH, App Paths, and Start menu shortcuts whose targets still exist.
        /// </summary>
        private void LoadInUsePaths()
        {
            _inUsePaths.Clear();
            LoadPathEntries(Environment.GetEnvironmentVariable("PATH"));
            LoadPathEntries(Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User));
            LoadPathEntries(Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine));
            LoadAppPathHive(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths");
            LoadAppPathHive(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\App Paths");
            LoadAppPathHive(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths");
            LoadStartMenuInUse(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms));
            LoadStartMenuInUse(Environment.GetFolderPath(Environment.SpecialFolder.Programs));
        }

        private void LoadPathEntries(string pathValue)
        {
            if (string.IsNullOrEmpty(pathValue))
            {
                return;
            }
            string[] parts = pathValue.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                AddInUsePath(parts[i]);
            }
        }

        private void LoadAppPathHive(RegistryKey root, string sub)
        {
            RegistryKey key = null;
            try
            {
                key = root.OpenSubKey(sub);
                if (key == null)
                {
                    return;
                }
                string[] names = key.GetSubKeyNames();
                for (int i = 0; i < names.Length; i++)
                {
                    RegistryKey item = null;
                    try
                    {
                        item = key.OpenSubKey(names[i]);
                        if (item == null)
                        {
                            continue;
                        }
                        string exe = PathUtil.ExtractExecutable(Convert.ToString(item.GetValue(null)));
                        if (PathUtil.FileExistsLoose(exe))
                        {
                            AddInUsePath(exe);
                        }
                    }
                    catch
                    {
                    }
                    finally
                    {
                        if (item != null) item.Close();
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (key != null) key.Close();
            }
        }

        private void LoadStartMenuInUse(string root)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
            {
                return;
            }
            string[] files;
            try
            {
                files = Directory.GetFiles(root, "*.lnk", SearchOption.AllDirectories);
            }
            catch
            {
                return;
            }
            for (int i = 0; i < files.Length; i++)
            {
                string target = PathUtil.ResolveShortcut(files[i]);
                if (!string.IsNullOrEmpty(target) && PathUtil.FileExistsLoose(target) && !IsWindowsPath(target))
                {
                    AddInUsePath(target);
                }
            }
        }

        /// <summary>Records an in-use folder and adds its name to the match list.</summary>
        private void AddInUsePath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }
            try
            {
                string expanded = PathUtil.ResolveWindowsPath(path.Trim().Trim('"'));
                if (string.IsNullOrEmpty(expanded))
                {
                    return;
                }
                string full = PathUtil.NormalizePath(expanded);
                if (full.Length == 0)
                {
                    return;
                }
                string dir = full;
                if (File.Exists(full) || (!Directory.Exists(full) && Path.HasExtension(full)))
                {
                    dir = Path.GetDirectoryName(full);
                }
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                {
                    return;
                }
                dir = PathUtil.NormalizePath(dir);
                AddUniquePath(_inUsePaths, dir);
                AddToken(Path.GetFileName(dir));
                string leaf = Path.GetFileName(dir);
                if (string.Equals(leaf, "bin", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(leaf, "Scripts", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(leaf, "cmd", StringComparison.OrdinalIgnoreCase))
                {
                    string parent = Path.GetDirectoryName(dir);
                    if (!string.IsNullOrEmpty(parent))
                    {
                        parent = PathUtil.NormalizePath(parent);
                        AddUniquePath(_inUsePaths, parent);
                        AddToken(Path.GetFileName(parent));
                    }
                }
            }
            catch
            {
            }
        }

        private static void AddUniquePath(List<string> list, string path)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], path, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }
            list.Add(path);
        }

        private void LoadRunningPaths()
        {
            _runningPaths.Clear();
            Process[] processes = Process.GetProcesses();
            for (int i = 0; i < processes.Length; i++)
            {
                try
                {
                    if (processes[i].MainModule != null)
                    {
                        _runningPaths.Add(PathUtil.NormalizePath(processes[i].MainModule.FileName));
                    }
                }
                catch
                {
                }
            }
        }

        /// <summary>Scans only the first level of common software folders and product folders under publishers. Documents, Desktop, and Downloads are skipped.</summary>
        private void ScanFileRoots(List<Finding> findings)
        {
            List<string> roots = new List<string>();
            AddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
            AddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
            AddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
            AddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
            AddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
            string localLow = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"AppData\LocalLow");
            AddRoot(roots, localLow);
            AddRoot(roots, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"));
            AddRoot(roots, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Common"));
            for (int i = 0; i < roots.Count; i++)
            {
                ScanDirectoryChildren(findings, roots[i], false);
            }

            ScanProfileDotFolders(findings);
            ScanStartMenuShortcuts(findings, Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms));
            ScanStartMenuShortcuts(findings, Environment.GetFolderPath(Environment.SpecialFolder.Programs));
        }

        private void ScanDirectoryChildren(List<Finding> findings, string root, bool parentIsPublisher)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
            {
                return;
            }
            string[] dirs;
            try
            {
                dirs = Directory.GetDirectories(root);
            }
            catch
            {
                return;
            }
            for (int i = 0; i < dirs.Length; i++)
            {
                string dir = dirs[i];
                string name = Path.GetFileName(dir);
                if (ShouldSkipFolderName(name) || IsUserProtected(dir) || IsExactSystemRoot(dir))
                {
                    continue;
                }
                if (IsUnderInstallLocation(dir) || IsRunningUnder(dir) || MatchesInstalled(name))
                {
                    continue;
                }
                if (HasInstalledAppUnder(dir) || LooksLikePublisherFolder(name))
                {
                    ScanPublisherChildren(findings, dir);
                    continue;
                }
                // Portable tools often have no uninstall entry, but they still appear in PATH, App Paths, or the Start menu.
                if (IsInUseTree(dir))
                {
                    continue;
                }
                if (parentIsPublisher && MatchesInstalled(name))
                {
                    continue;
                }
                AddFinding(findings, FindingCategory.File, FindingStatus.Leftover, name, dir,
                    Lang.ReasonFolder, "");
            }

            if (root.EndsWith(@"\Programs\Common", StringComparison.OrdinalIgnoreCase))
            {
                ScanLooseFiles(findings, root);
            }
        }

        /// <summary>A publisher folder may still be in use, so only unmatched product subfolders are reported.</summary>
        private void ScanPublisherChildren(List<Finding> findings, string publisherDir)
        {
            string[] dirs;
            try
            {
                dirs = Directory.GetDirectories(publisherDir);
            }
            catch
            {
                return;
            }
            for (int i = 0; i < dirs.Length; i++)
            {
                string dir = dirs[i];
                string name = Path.GetFileName(dir);
                if (ShouldSkipFolderName(name) || IsUserProtected(dir))
                {
                    continue;
                }
                if (IsUnderInstallLocation(dir) || IsRunningUnder(dir) || MatchesInstalled(name) || HasInstalledAppUnder(dir) || IsInUseTree(dir))
                {
                    continue;
                }
                AddFinding(findings, FindingCategory.File, FindingStatus.Leftover, name, dir,
                    Lang.ReasonPublisherChild, publisherDir);
            }
        }

        private void ScanLooseFiles(List<Finding> findings, string root)
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(root);
            }
            catch
            {
                return;
            }
            for (int i = 0; i < files.Length; i++)
            {
                string file = files[i];
                string ext = Path.GetExtension(file);
                if (!ext.Equals(".dll", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".exe", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".node", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (PathUtil.IsProtected(file, _protectedPaths) && IsUserProtected(file))
                {
                    continue;
                }
                string name = Path.GetFileNameWithoutExtension(file);
                if (MatchesInstalled(name) || IsUnderInstallLocation(file) || IsRunningUnder(file) || IsInUseTree(file))
                {
                    continue;
                }
                AddFinding(findings, FindingCategory.File, FindingStatus.Leftover, PathUtil.GuessSoftwareFromPath(file), file,
                    Lang.ReasonLooseFile, "");
            }
        }

        private void ScanProfileDotFolders(List<Finding> findings)
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] dirs;
            try
            {
                dirs = Directory.GetDirectories(profile);
            }
            catch
            {
                return;
            }
            for (int i = 0; i < dirs.Length; i++)
            {
                string name = Path.GetFileName(dirs[i]);
                if (!name.StartsWith(".") || name == "." || name == "..")
                {
                    continue;
                }
                if (MatchesInstalled(name.TrimStart('.')) || MatchesInstalled(name) || IsUserProtected(dirs[i]) || IsCommonUserDotFolder(name) || IsInUseTree(dirs[i]))
                {
                    continue;
                }
                AddFinding(findings, FindingCategory.File, FindingStatus.Leftover, name, dirs[i],
                    Lang.ReasonDotFolder, "");
            }
        }

        private void ScanStartMenuShortcuts(List<Finding> findings, string root)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
            {
                return;
            }
            string[] files;
            try
            {
                files = Directory.GetFiles(root, "*.lnk", SearchOption.AllDirectories);
            }
            catch
            {
                return;
            }
            for (int i = 0; i < files.Length; i++)
            {
                string target = PathUtil.ResolveShortcut(files[i]);
                if (string.IsNullOrEmpty(target))
                {
                    continue;
                }
                if (PathUtil.FileExistsLoose(target))
                {
                    continue;
                }
                if (IsUserProtected(files[i]) || IsMicrosoftName(Path.GetFileNameWithoutExtension(files[i])))
                {
                    continue;
                }
                AddFinding(findings, FindingCategory.File, FindingStatus.Orphan, Path.GetFileNameWithoutExtension(files[i]), files[i],
                    Lang.ReasonStartMenu, target);
            }
        }

        /// <summary>Software registry keys, missing CLSID servers, and file associations that point to missing programs.</summary>
        private void ScanRegistryLeftovers(List<Finding> findings)
        {
            ScanSoftwareKeys(findings, Registry.CurrentUser, @"Software", "HKCU\\Software");
            ScanSoftwareKeys(findings, Registry.LocalMachine, @"Software", "HKLM\\Software");
            ScanSoftwareKeys(findings, Registry.LocalMachine, @"Software\WOW6432Node", "HKLM\\Software\\WOW6432Node");
            ScanOrphanClasses(findings, Registry.CurrentUser, @"Software\Classes", "HKCU\\Software\\Classes");
            ScanOrphanClasses(findings, Registry.LocalMachine, @"Software\Classes", "HKLM\\Software\\Classes");
        }

        private void ScanSoftwareKeys(List<Finding> findings, RegistryKey root, string sub, string displayRoot)
        {
            RegistryKey key = null;
            try
            {
                key = root.OpenSubKey(sub);
                if (key == null)
                {
                    return;
                }
                string[] names = key.GetSubKeyNames();
                for (int i = 0; i < names.Length; i++)
                {
                    string name = names[i];
                    if (ShouldSkipRegistryName(name) || MatchesInstalled(name))
                    {
                        continue;
                    }
                    string path = displayRoot + "\\" + name;
                    if (IsUserProtected(path))
                    {
                        continue;
                    }
                    AddFinding(findings, FindingCategory.Registry, FindingStatus.Leftover, name, path,
                        Lang.ReasonRegistryKey, "");
                }
            }
            catch
            {
            }
            finally
            {
                if (key != null) key.Close();
            }
        }

        private void ScanOrphanClasses(List<Finding> findings, RegistryKey root, string sub, string displayRoot)
        {
            RegistryKey classes = null;
            try
            {
                classes = root.OpenSubKey(sub);
                if (classes == null)
                {
                    return;
                }
                RegistryKey clsid = classes.OpenSubKey("CLSID");
                if (clsid != null)
                {
                    string[] ids = clsid.GetSubKeyNames();
                    for (int i = 0; i < ids.Length; i++)
                    {
                        CheckClassServer(findings, clsid, ids[i], displayRoot + "\\CLSID\\" + ids[i], "InprocServer32");
                        CheckClassServer(findings, clsid, ids[i], displayRoot + "\\CLSID\\" + ids[i], "LocalServer32");
                    }
                    clsid.Close();
                }

                string[] names = classes.GetSubKeyNames();
                for (int i = 0; i < names.Length; i++)
                {
                    string name = names[i];
                    if (name.StartsWith(".") || string.Equals(name, "CLSID", StringComparison.OrdinalIgnoreCase) || IsBuiltinProgId(name))
                    {
                        continue;
                    }
                    RegistryKey prog = null;
                    try
                    {
                        prog = classes.OpenSubKey(name + @"\shell\open\command");
                        if (prog == null)
                        {
                            continue;
                        }
                        string cmd = Convert.ToString(prog.GetValue(null));
                        string exe = PathUtil.ExtractExecutable(cmd);
                        if (string.IsNullOrEmpty(exe) || PathUtil.FileExistsLoose(exe))
                        {
                            continue;
                        }
                        if (IsWindowsPath(exe))
                        {
                            continue;
                        }
                        string prefix = name.Contains(".") ? name.Split('.')[0] : name;
                        if (MatchesInstalled(prefix) || MatchesInstalledPathToken(prefix))
                        {
                            continue;
                        }
                        AddFinding(findings, FindingCategory.Registry, FindingStatus.Orphan, name, displayRoot + "\\" + name,
                            Lang.ReasonAssociation, exe);
                    }
                    catch
                    {
                    }
                    finally
                    {
                        if (prog != null) prog.Close();
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (classes != null) classes.Close();
            }
        }

        private void CheckClassServer(List<Finding> findings, RegistryKey clsidRoot, string id, string displayPath, string server)
        {
            RegistryKey key = null;
            try
            {
                key = clsidRoot.OpenSubKey(id + "\\" + server);
                if (key == null)
                {
                    return;
                }
                string raw = Convert.ToString(key.GetValue(null));
                string file = PathUtil.ExtractExecutable(raw);
                if (string.IsNullOrEmpty(file) || file.IndexOf('\\') < 0)
                {
                    return;
                }
                if (!Path.IsPathRooted(Environment.ExpandEnvironmentVariables(file.Trim().Trim('"'))) &&
                    !file.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase) &&
                    !file.StartsWith(@"System32\", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
                if (file.IndexOf(@"\Microsoft\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    file.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return;
                }
                if (PathUtil.FileExistsLoose(file) || IsWindowsPath(file))
                {
                    return;
                }
                string software = PathUtil.GuessSoftwareFromPath(file);
                if (string.IsNullOrEmpty(software))
                {
                    software = id;
                }
                AddFinding(findings, FindingCategory.Registry, FindingStatus.Orphan, software, displayPath,
                    Lang.ReasonClsid, file);
            }
            catch
            {
            }
            finally
            {
                if (key != null) key.Close();
            }
        }

        /// <summary>Run entries, Startup folders, non-system services, and scheduled tasks. Built-in services are skipped.</summary>
        private void ScanStartup(List<Finding> findings)
        {
            ScanRunKey(findings, Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run");
            ScanRunKey(findings, Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\RunOnce", "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\RunOnce");
            ScanRunKey(findings, Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Run", "HKLM\\Software\\Microsoft\\Windows\\CurrentVersion\\Run");
            ScanRunKey(findings, Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\RunOnce", "HKLM\\Software\\Microsoft\\Windows\\CurrentVersion\\RunOnce");
            ScanRunKey(findings, Registry.LocalMachine, @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "HKLM\\Software\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\Run");

            ScanStartupFolder(findings, Environment.GetFolderPath(Environment.SpecialFolder.Startup));
            ScanStartupFolder(findings, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup));
            ScanServices(findings);
            ScanScheduledTasks(findings);
        }

        private void ScanRunKey(List<Finding> findings, RegistryKey root, string sub, string displayRoot)
        {
            RegistryKey key = null;
            try
            {
                key = root.OpenSubKey(sub);
                if (key == null)
                {
                    return;
                }
                string[] names = key.GetValueNames();
                for (int i = 0; i < names.Length; i++)
                {
                    string valueName = names[i];
                    string cmd = Convert.ToString(key.GetValue(valueName));
                    string exe = PathUtil.ExtractExecutable(cmd);
                    if (IsWindowsPath(exe) || IsMicrosoftName(valueName))
                    {
                        continue;
                    }
                    bool exists = PathUtil.FileExistsLoose(exe);
                    string software = GuessSoftware(valueName, exe);
                    FindingStatus status;
                    string reason;
                    if (!exists)
                    {
                        status = FindingStatus.Orphan;
                        reason = Lang.ReasonRunMissing;
                    }
                    else if (MatchesInstalled(software) || MatchesInstalled(valueName) || IsUnderInstallLocation(exe) || IsInUseTree(exe))
                    {
                        status = FindingStatus.Installed;
                        reason = Lang.ReasonStillUsed;
                    }
                    else
                    {
                        status = FindingStatus.Leftover;
                        reason = Lang.ReasonRunLeftover;
                    }
                    AddFinding(findings, FindingCategory.Startup, status, software, displayRoot + " :: " + valueName, reason, cmd);
                }
            }
            catch
            {
            }
            finally
            {
                if (key != null) key.Close();
            }
        }

        private void ScanStartupFolder(List<Finding> findings, string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                return;
            }
            string[] files;
            try
            {
                files = Directory.GetFiles(folder);
            }
            catch
            {
                return;
            }
            for (int i = 0; i < files.Length; i++)
            {
                string file = files[i];
                string name = Path.GetFileName(file);
                if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                string target = file;
                if (file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                {
                    string resolved = PathUtil.ResolveShortcut(file);
                    if (!string.IsNullOrEmpty(resolved))
                    {
                        target = resolved;
                    }
                }
                if (IsWindowsPath(target))
                {
                    continue;
                }
                bool exists = PathUtil.FileExistsLoose(target);
                string software = GuessSoftware(Path.GetFileNameWithoutExtension(file), target);
                FindingStatus status;
                string reason;
                if (!exists)
                {
                    status = FindingStatus.Orphan;
                    reason = Lang.ReasonStartupFolderMissing;
                }
                else if (MatchesInstalled(software) || IsUnderInstallLocation(target) || IsInUseTree(target))
                {
                    status = FindingStatus.Installed;
                    reason = Lang.ReasonStillUsed;
                }
                else
                {
                    status = FindingStatus.Leftover;
                    reason = Lang.ReasonStartupFolderLeftover;
                }
                AddFinding(findings, FindingCategory.Startup, status, software, file, reason, target);
            }
        }

        private void ScanServices(List<Finding> findings)
        {
            RegistryKey key = null;
            try
            {
                key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services");
                if (key == null)
                {
                    return;
                }
                string[] names = key.GetSubKeyNames();
                for (int i = 0; i < names.Length; i++)
                {
                    RegistryKey svc = null;
                    try
                    {
                        svc = key.OpenSubKey(names[i]);
                        if (svc == null)
                        {
                            continue;
                        }
                        string image = Convert.ToString(svc.GetValue("ImagePath"));
                        string exe = PathUtil.ExtractExecutable(image);
                        if (string.IsNullOrEmpty(exe) || IsWindowsPath(exe))
                        {
                            continue;
                        }
                        bool exists = PathUtil.FileExistsLoose(exe);
                        string software = GuessSoftware(names[i], exe);
                        if (IsMicrosoftName(names[i]) || IsMicrosoftName(software) || exe.IndexOf(@"\Microsoft\", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            continue;
                        }
                        if (MatchesInstalled(software) || IsUnderInstallLocation(exe) || IsInUseTree(exe) || MatchesInstalled(names[i]) || MatchesInstalledPathToken(software))
                        {
                            AddFinding(findings, FindingCategory.Startup, FindingStatus.Installed, software,
                                "HKLM\\SYSTEM\\CurrentControlSet\\Services\\" + names[i],
                                exists ? Lang.ReasonServiceInstalled : Lang.ReasonServiceInstalledMissing, image);
                            continue;
                        }
                        FindingStatus status = exists ? FindingStatus.Leftover : FindingStatus.Orphan;
                        string reason = exists
                            ? Lang.ReasonServiceLeftover
                            : Lang.ReasonServiceMissing;
                        AddFinding(findings, FindingCategory.Startup, status, software,
                            "HKLM\\SYSTEM\\CurrentControlSet\\Services\\" + names[i], reason, image);
                    }
                    catch
                    {
                    }
                    finally
                    {
                        if (svc != null) svc.Close();
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (key != null) key.Close();
            }
        }

        private void ScanScheduledTasks(List<Finding> findings)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "schtasks.exe";
                psi.Arguments = "/query /fo LIST /v";
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;
                Process p = Process.Start(psi);
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                string[] lines = output.Replace("\r\n", "\n").Split('\n');
                string taskName = "";
                string taskToRun = "";
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (line.StartsWith("TaskName:", StringComparison.OrdinalIgnoreCase) ||
                        line.StartsWith("任务名:", StringComparison.OrdinalIgnoreCase))
                    {
                        FlushTask(findings, taskName, taskToRun);
                        taskName = AfterColon(line);
                        taskToRun = "";
                    }
                    else if (line.StartsWith("Task To Run:", StringComparison.OrdinalIgnoreCase) ||
                             line.StartsWith("要运行的任务:", StringComparison.OrdinalIgnoreCase))
                    {
                        taskToRun = AfterColon(line);
                    }
                }
                FlushTask(findings, taskName, taskToRun);
            }
            catch
            {
            }
        }

        private void FlushTask(List<Finding> findings, string taskName, string taskToRun)
        {
            if (string.IsNullOrEmpty(taskName) || string.IsNullOrEmpty(taskToRun))
            {
                return;
            }
            if (taskName.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            string exe = PathUtil.ExtractExecutable(taskToRun);
            if (IsWindowsPath(exe))
            {
                return;
            }
            bool exists = PathUtil.FileExistsLoose(exe);
            string software = GuessSoftware(taskName, exe);
            FindingStatus status;
            string reason;
            if (!exists)
            {
                status = FindingStatus.Orphan;
                reason = Lang.ReasonTaskMissing;
            }
            else if (MatchesInstalled(software) || IsUnderInstallLocation(exe) || IsInUseTree(exe))
            {
                status = FindingStatus.Installed;
                reason = Lang.ReasonStillUsed;
            }
            else
            {
                status = FindingStatus.Leftover;
                reason = Lang.ReasonTaskLeftover;
            }
            AddFinding(findings, FindingCategory.Startup, status, software, "TASK " + taskName, reason, taskToRun);
        }

        /// <summary>Context-menu handlers and static verbs on files, folders, drives, and extensions.</summary>
        private void ScanContextMenus(List<Finding> findings)
        {
            string[] objects = new string[] { "*", "Directory", @"Directory\Background", "Folder", "Drive", "AllFilesystemObjects" };
            for (int i = 0; i < objects.Length; i++)
            {
                ScanHandlerRoot(findings, Registry.CurrentUser, @"Software\Classes\" + objects[i] + @"\shellex\ContextMenuHandlers",
                    "HKCU\\Software\\Classes\\" + objects[i] + @"\shellex\ContextMenuHandlers");
                ScanHandlerRoot(findings, Registry.LocalMachine, @"Software\Classes\" + objects[i] + @"\shellex\ContextMenuHandlers",
                    "HKLM\\Software\\Classes\\" + objects[i] + @"\shellex\ContextMenuHandlers");
                ScanShellVerbs(findings, Registry.CurrentUser, @"Software\Classes\" + objects[i] + @"\shell",
                    "HKCU\\Software\\Classes\\" + objects[i] + @"\shell");
                ScanShellVerbs(findings, Registry.LocalMachine, @"Software\Classes\" + objects[i] + @"\shell",
                    "HKLM\\Software\\Classes\\" + objects[i] + @"\shell");
            }
            ScanExtensionHandlers(findings, Registry.CurrentUser, @"Software\Classes", "HKCU\\Software\\Classes");
            ScanExtensionHandlers(findings, Registry.LocalMachine, @"Software\Classes", "HKLM\\Software\\Classes");
        }

        private void ScanExtensionHandlers(List<Finding> findings, RegistryKey root, string classesPath, string displayRoot)
        {
            RegistryKey classes = null;
            try
            {
                classes = root.OpenSubKey(classesPath);
                if (classes == null)
                {
                    return;
                }
                string[] names = classes.GetSubKeyNames();
                for (int i = 0; i < names.Length; i++)
                {
                    if (!names[i].StartsWith("."))
                    {
                        continue;
                    }
                    ScanHandlerRoot(findings, classes, names[i] + @"\ShellEx\ContextMenuHandlers",
                        displayRoot + "\\" + names[i] + @"\ShellEx\ContextMenuHandlers");
                    ScanShellVerbs(findings, classes, names[i] + @"\shell",
                        displayRoot + "\\" + names[i] + @"\shell");
                }
            }
            catch
            {
            }
            finally
            {
                if (classes != null) classes.Close();
            }
        }

        private void ScanHandlerRoot(List<Finding> findings, RegistryKey root, string sub, string displayRoot)
        {
            RegistryKey key = null;
            try
            {
                key = root.OpenSubKey(sub);
                if (key == null)
                {
                    return;
                }
                string[] names = key.GetSubKeyNames();
                for (int i = 0; i < names.Length; i++)
                {
                    RegistryKey handler = null;
                    try
                    {
                        handler = key.OpenSubKey(names[i]);
                        string clsid = handler == null ? "" : Convert.ToString(handler.GetValue(null));
                        string dll = ResolveClsidServer(clsid);
                        if (IsMicrosoftHandler(names[i], dll))
                        {
                            continue;
                        }
                        bool exists = string.IsNullOrEmpty(dll) || PathUtil.FileExistsLoose(dll);
                        string software = GuessSoftware(names[i], dll);
                        FindingStatus status;
                        string reason;
                        if (!string.IsNullOrEmpty(dll) && !PathUtil.FileExistsLoose(dll))
                        {
                            status = FindingStatus.Orphan;
                            reason = Lang.ReasonMenuDllMissing;
                        }
                        else if (MatchesInstalled(software) || MatchesInstalled(names[i]) || IsUnderInstallLocation(dll) || IsInUseTree(dll))
                        {
                            status = FindingStatus.Installed;
                            reason = Lang.ReasonMenuInstalled;
                        }
                        else
                        {
                            status = FindingStatus.Leftover;
                            reason = Lang.ReasonMenuLeftover;
                        }
                        AddFinding(findings, FindingCategory.ContextMenu, status, software, displayRoot + "\\" + names[i], reason,
                            string.IsNullOrEmpty(dll) ? clsid : dll);
                    }
                    catch
                    {
                    }
                    finally
                    {
                        if (handler != null) handler.Close();
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (key != null) key.Close();
            }
        }

        private void ScanShellVerbs(List<Finding> findings, RegistryKey root, string sub, string displayRoot)
        {
            RegistryKey key = null;
            try
            {
                key = root.OpenSubKey(sub);
                if (key == null)
                {
                    return;
                }
                string[] names = key.GetSubKeyNames();
                for (int i = 0; i < names.Length; i++)
                {
                    if (IsBuiltinVerb(names[i]))
                    {
                        continue;
                    }
                    RegistryKey cmd = null;
                    try
                    {
                        cmd = key.OpenSubKey(names[i] + @"\command");
                        string command = cmd == null ? "" : Convert.ToString(cmd.GetValue(null));
                        string exe = PathUtil.ExtractExecutable(command);
                        if (IsWindowsPath(exe) || IsMicrosoftName(names[i]))
                        {
                            continue;
                        }
                        bool exists = string.IsNullOrEmpty(exe) || PathUtil.FileExistsLoose(exe);
                        string software = GuessSoftware(names[i], exe);
                        FindingStatus status;
                        string reason;
                        if (!string.IsNullOrEmpty(exe) && !exists)
                        {
                            status = FindingStatus.Orphan;
                            reason = Lang.ReasonVerbMissing;
                        }
                        else if (MatchesInstalled(software) || MatchesInstalled(names[i]) || IsUnderInstallLocation(exe) || IsInUseTree(exe))
                        {
                            status = FindingStatus.Installed;
                            reason = Lang.ReasonVerbInstalled;
                        }
                        else
                        {
                            status = FindingStatus.Review;
                            reason = Lang.ReasonVerbReview;
                        }
                        AddFinding(findings, FindingCategory.ContextMenu, status, software, displayRoot + "\\" + names[i], reason, command);
                    }
                    catch
                    {
                    }
                    finally
                    {
                        if (cmd != null) cmd.Close();
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (key != null) key.Close();
            }
        }

        private string ResolveClsidServer(string clsid)
        {
            if (string.IsNullOrEmpty(clsid))
            {
                return "";
            }
            string id = clsid.Trim();
            string[] paths = new string[]
            {
                @"Software\Classes\CLSID\" + id + @"\InprocServer32",
                @"Software\Classes\WOW6432Node\CLSID\" + id + @"\InprocServer32"
            };
            RegistryKey[] roots = new RegistryKey[] { Registry.CurrentUser, Registry.LocalMachine };
            for (int r = 0; r < roots.Length; r++)
            {
                for (int i = 0; i < paths.Length; i++)
                {
                    RegistryKey key = null;
                    try
                    {
                        key = roots[r].OpenSubKey(paths[i]);
                        if (key != null)
                        {
                            string v = Convert.ToString(key.GetValue(null));
                            if (!string.IsNullOrEmpty(v))
                            {
                                return Environment.ExpandEnvironmentVariables(v.Trim().Trim('"'));
                            }
                        }
                    }
                    catch
                    {
                    }
                    finally
                    {
                        if (key != null) key.Close();
                    }
                }
            }
            return "";
        }

        private bool MatchesInstalled(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }
            for (int i = 0; i < _installedTokens.Count; i++)
            {
                if (NameUtil.NamesMatch(name, _installedTokens[i]))
                {
                    return true;
                }
            }
            // A short vendor prefix can appear in both installed products and leftover registry keys.
            if (name.StartsWith("360", StringComparison.OrdinalIgnoreCase) && MatchesInstalledPathToken("360"))
            {
                return true;
            }
            return MatchesInstalledPathToken(name);
        }

        private bool MatchesInstalledPathToken(string name)
        {
            string token = NameUtil.Normalize(name);
            if (token.Length < 3)
            {
                return false;
            }
            for (int i = 0; i < _apps.Count; i++)
            {
                string blob = NameUtil.Normalize(
                    (_apps[i].InstallLocation ?? "") + " " +
                    (_apps[i].DisplayIcon ?? "") + " " +
                    (_apps[i].UninstallString ?? "") + " " +
                    (_apps[i].DisplayName ?? "") + " " +
                    (_apps[i].Publisher ?? ""));
                if (blob.IndexOf(token, StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private bool LooksLikePublisherFolder(string name)
        {
            for (int i = 0; i < _apps.Count; i++)
            {
                if (NameUtil.NamesMatch(name, _apps[i].Publisher))
                {
                    return true;
                }
            }
            return false;
        }

        private bool HasInstalledAppUnder(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }
            for (int i = 0; i < _installLocations.Count; i++)
            {
                if (PathUtil.PathEqualsOrUnder(_installLocations[i], path))
                {
                    return true;
                }
            }
            return false;
        }

        private static string InferInstallLocation(string displayIcon, string uninstallString)
        {
            string exe = PathUtil.ExtractExecutable(displayIcon);
            if (string.IsNullOrEmpty(exe) || !PathUtil.FileExistsLoose(exe))
            {
                exe = PathUtil.ExtractExecutable(uninstallString);
            }
            if (string.IsNullOrEmpty(exe))
            {
                return "";
            }
            try
            {
                string full = PathUtil.NormalizePath(exe);
                string dir = Path.GetDirectoryName(full);
                return dir ?? "";
            }
            catch
            {
                return "";
            }
        }

        private bool IsUnderInstallLocation(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }
            for (int i = 0; i < _installLocations.Count; i++)
            {
                if (PathUtil.PathEqualsOrUnder(path, _installLocations[i]))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>True when the folder is in use, or contains a program still referenced by PATH or the Start menu.</summary>
        private bool IsInUseTree(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }
            for (int i = 0; i < _inUsePaths.Count; i++)
            {
                if (PathUtil.PathEqualsOrUnder(path, _inUsePaths[i]) || PathUtil.PathEqualsOrUnder(_inUsePaths[i], path))
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsRunningUnder(string path)
        {
            for (int i = 0; i < _runningPaths.Count; i++)
            {
                if (PathUtil.PathEqualsOrUnder(_runningPaths[i], path))
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsUserProtected(string path)
        {
            return PathUtil.IsProtectedEntry(path, _protectedPaths);
        }

        private static bool IsExactSystemRoot(string path)
        {
            string[] roots = PathUtil.GetSystemProtectedRoots();
            string full = PathUtil.NormalizePath(path);
            for (int i = 0; i < roots.Length; i++)
            {
                if (string.Equals(full, PathUtil.NormalizePath(roots[i]), StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private string GuessSoftware(string name, string path)
        {
            string fromPath = PathUtil.GuessSoftwareFromPath(path);
            if (!string.IsNullOrEmpty(fromPath) && !fromPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                return fromPath;
            }
            if (!string.IsNullOrEmpty(name))
            {
                return name.Trim('\\');
            }
            return fromPath;
        }

        private void AddFinding(List<Finding> findings, FindingCategory category, FindingStatus status, string software, string path, string reason, string extra)
        {
            if (IsUserProtected(path))
            {
                return;
            }
            string key = category.ToString() + "|" + path;
            if (_seen.Contains(key))
            {
                return;
            }
            _seen.Add(key);
            Finding f = new Finding();
            f.Category = category;
            f.Status = status;
            f.Software = string.IsNullOrEmpty(software) ? Lang.UnknownSoftware : software;
            f.Path = path;
            f.Reason = reason;
            f.Extra = extra ?? "";
            f.Selected = false;
            findings.Add(f);
        }

        private void AddToken(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                return;
            }
            string n = NameUtil.Normalize(token);
            if (n.Length < 3)
            {
                return;
            }
            if (!_installedTokens.Contains(token))
            {
                _installedTokens.Add(token);
            }
        }

        private static void AddRoot(List<string> roots, string path)
        {
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path) && !roots.Contains(path))
            {
                roots.Add(path);
            }
        }

        /// <summary>System, driver, and user-profile folders are not treated as uninstall leftovers.</summary>
        private static bool ShouldSkipFolderName(string name)
        {
            string[] skip = new string[]
            {
                "Microsoft", "Windows", "Windows Defender", "Windows Mail", "Windows Media Player",
                "Windows NT", "Windows Photo Viewer", "WindowsPowerShell", "Internet Explorer",
                "Common Files", "Package Cache", "Reference Assemblies", "MSBuild", "dotnet",
                "Intel", "NVIDIA Corporation", "AMD", "Realtek", "Temp", "Packages", "TempState",
                "CrashDumps", "D3DSCache", "Comms", "ConnectedDevicesPlatform", "PlaceholderTileLogoFolder",
                "Application Data", "History", "Temporary Internet Files", "INetCache", "INetCookies",
                "Microsoft_Corporation", "WindowsApps", "ModifiableWindowsApps", "Programs",
                "Desktop", "Documents", "Downloads", "Favorites", "Links", "Music", "Pictures", "Videos",
                "Searches", "Saved Games", "Contacts", "OneDrive", "Public", "Default", "All Users",
                "Start Menu", "Startup", "Templates", "SendTo", "Recent", "NetHood", "PrintHood",
                "ElevatedDiagnostics", "VirtualStore", "assembly", "Installer",
                "SoftwareDistribution", "USOPrivate", "USOShared", "ssh", "OEM Links",
                "regid.1991-06.com.microsoft", "「开始」菜单", "桌面", "程序"
            };
            for (int i = 0; i < skip.Length; i++)
            {
                if (string.Equals(name, skip[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            if (name.StartsWith("Windows ", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Microsoft ", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Windows", StringComparison.OrdinalIgnoreCase) && name.Length > 7)
            {
                return true;
            }
            string[] extra = new string[]
            {
                "DIFX", "InstallShield Installation Information", "Common Files",
                "Windows Defender Advanced Threat Protection", "Microsoft Update Health Tools"
            };
            for (int i = 0; i < extra.Length; i++)
            {
                if (string.Equals(name, extra[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return name.StartsWith(".");
        }

        /// <summary>Skips Windows registry keys and plain GUID key names.</summary>
        private static bool ShouldSkipRegistryName(string name)
        {
            string[] skip = new string[]
            {
                "Microsoft", "Classes", "Policies", "Wow6432Node", "Clients", "RegisteredApplications",
                "WOW6432Node", "ODBC", "Intel", "NVIDIA Corporation", "AMD", "Realtek", "Partner",
                "MozillaPlugins", "Clients", "Program Groups", "Secure", "Windows", "Windows NT"
            };
            for (int i = 0; i < skip.Length; i++)
            {
                if (string.Equals(name, skip[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            if (name.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("Windows", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (name.Length >= 38 && name[0] == '{' && name[name.Length - 1] == '}')
            {
                return true;
            }
            string[] extra = new string[]
            {
                "AppDataLow", "KitTipCLSID", "PCGUID", "DefaultUserEnvironment", "OEM",
                "OpenSSH", "DeviceInfo", "roamingdevice"
            };
            for (int i = 0; i < extra.Length; i++)
            {
                if (string.Equals(name, extra[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsCommonUserDotFolder(string name)
        {
            string[] skip = new string[]
            {
                ".ssh", ".config", ".local", ".cache", ".gnupg", ".vscode", ".cursor",
                ".docker", ".npm", ".nuget", ".templateengine", ".dotnet"
            };
            for (int i = 0; i < skip.Length; i++)
            {
                if (string.Equals(name, skip[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsWindowsPath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }
            string resolved = PathUtil.ResolveWindowsPath(path);
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (PathUtil.PathEqualsOrUnder(resolved, windows))
            {
                return true;
            }
            string raw = path.Trim().Trim('"');
            return raw.StartsWith(@"System32\", StringComparison.OrdinalIgnoreCase) ||
                   raw.StartsWith(@"SysWOW64\", StringComparison.OrdinalIgnoreCase) ||
                   raw.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase) ||
                   raw.StartsWith(@"SystemRoot\", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsMicrosoftName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }
            return name.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Windows", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("OneDrive", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsMicrosoftHandler(string name, string dll)
        {
            if (IsMicrosoftName(name) || IsWindowsPath(dll))
            {
                return true;
            }
            string[] builtin = new string[]
            {
                "Open With", "Sharing", "WorkFolders", "ModernSharing", "SendTo", "CopyAsPathMenu",
                "New", "Library Location", "PintoStartScreen", "EnhancedStorageShell", "EncryptionMenu",
                "AccExt", "{90AA3A4E-1CBA-4233-B8BB-535773D48449}", "{a2a9545d-a0c2-42b4-9708-a0b2badd77c8}",
                "{596AB062-B4D2-4215-9F74-E9109B0A8153}", "{D6791A63-E7E2-4fee-BF52-5DED8E86E9B8}",
                "{fbeb8a05-beee-4442-804e-409d6c4515e9}"
            };
            for (int i = 0; i < builtin.Length; i++)
            {
                if (string.Equals(name, builtin[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsBuiltinProgId(string name)
        {
            string[] builtin = new string[]
            {
                "batfile", "cmdfile", "comfile", "exefile", "piffile", "scrfile",
                "MSSppLicenseFile", "MSStorageSense", "txtfile", "inifile", "regfile"
            };
            for (int i = 0; i < builtin.Length; i++)
            {
                if (string.Equals(name, builtin[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return name.StartsWith("MS", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsBuiltinVerb(string name)
        {
            string[] builtin = new string[]
            {
                "open", "opennew", "edit", "print", "printto", "explore", "find", "runas",
                "cmd", "powershell", "Preview", "enqueue", "Play", "PlayDrop", "removeproperties",
                "opennewprocess", "opennewtab", "opennewwindow", "pintohome",
                "UpdateEncryptionSettings", "UpdateEncryptionSettingsWork", "LaunchWorkfoldersControl"
            };
            for (int i = 0; i < builtin.Length; i++)
            {
                if (string.Equals(name, builtin[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static string GetString(RegistryKey key, string name)
        {
            object v = key.GetValue(name);
            return v == null ? "" : Convert.ToString(v);
        }

        private static string AfterColon(string line)
        {
            int i = line.IndexOf(':');
            if (i < 0 || i + 1 >= line.Length)
            {
                return "";
            }
            return line.Substring(i + 1).Trim();
        }

        private static void Report(Action<string> progress, Action<int> percent, string text, int value)
        {
            if (progress != null)
            {
                progress(text);
            }
            if (percent != null)
            {
                percent(value);
            }
        }
    }
}
