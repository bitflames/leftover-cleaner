using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.ServiceProcess;
using Microsoft.Win32;

namespace LeftoverCleaner
{
    /// <summary>Result of deleting one selected finding.</summary>
    internal sealed class CleanResult
    {
        public string Path;
        public bool Ok;
        public string Message;
    }

    /// <summary>Deletes checked files, registry keys, startup items, and context-menu entries. Protected paths are rejected.</summary>
    internal sealed class Cleaner
    {
        private readonly List<string> _protectedPaths;

        public Cleaner(List<string> protectedPaths)
        {
            _protectedPaths = protectedPaths ?? new List<string>();
        }

        /// <summary>Deletes by category. Restarts Explorer after context-menu changes so unloaded DLLs leave memory.</summary>
        public List<CleanResult> Delete(List<Finding> items)
        {
            List<CleanResult> results = new List<CleanResult>();
            bool needExplorerRestart = false;
            for (int i = 0; i < items.Count; i++)
            {
                Finding item = items[i];
                CleanResult result = new CleanResult();
                result.Path = item.Path;
                try
                {
                    if (PathUtil.IsProtectedEntry(item.Path, _protectedPaths))
                    {
                        throw new InvalidOperationException(Lang.ProtectedSkipped);
                    }
                    if (item.Category == FindingCategory.File)
                    {
                        DeleteFileOrDirectory(item.Path);
                    }
                    else if (item.Category == FindingCategory.Registry)
                    {
                        DeleteRegistryPath(item.Path);
                    }
                    else if (item.Category == FindingCategory.Startup)
                    {
                        DeleteStartup(item);
                    }
                    else if (item.Category == FindingCategory.ContextMenu)
                    {
                        DeleteRegistryPath(item.Path);
                        needExplorerRestart = true;
                    }
                    result.Ok = true;
                    result.Message = Lang.Deleted;
                }
                catch (Exception ex)
                {
                    result.Ok = false;
                    result.Message = ex.Message;
                    if (item.Category == FindingCategory.File || item.Category == FindingCategory.ContextMenu)
                    {
                        needExplorerRestart = true;
                    }
                }
                results.Add(result);
            }
            if (needExplorerRestart)
            {
                TryRestartExplorer();
            }
            return results;
        }

        private void DeleteFileOrDirectory(string path)
        {
            if (PathUtil.IsProtected(path, _protectedPaths))
            {
                throw new InvalidOperationException(Lang.ProtectedSkipped);
            }
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
                return;
            }
            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
                return;
            }
            throw new FileNotFoundException(Lang.PathMissing);
        }

        private void DeleteStartup(Finding item)
        {
            if (item.Path.StartsWith("TASK ", StringComparison.OrdinalIgnoreCase))
            {
                string task = item.Path.Substring(5);
                RunHidden("schtasks.exe", "/delete /tn \"" + task + "\" /f");
                return;
            }
            if (item.Path.IndexOf(@"CurrentControlSet\Services\", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string name = item.Path.Substring(item.Path.LastIndexOf('\\') + 1);
                TryStopService(name);
                RunHidden("sc.exe", "delete \"" + name + "\"");
                return;
            }
            int split = item.Path.IndexOf(" :: ");
            if (split > 0)
            {
                string keyPath = item.Path.Substring(0, split);
                string valueName = item.Path.Substring(split + 4);
                DeleteRegistryValue(keyPath, valueName);
                return;
            }
            DeleteFileOrDirectory(item.Path);
        }

        private static void TryStopService(string name)
        {
            try
            {
                ServiceController sc = new ServiceController(name);
                if (sc.Status != ServiceControllerStatus.Stopped)
                {
                    sc.Stop();
                    sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(8));
                }
            }
            catch
            {
            }
        }

        private static void DeleteRegistryPath(string displayPath)
        {
            RegistryKey root;
            string sub;
            ParseRegistryPath(displayPath, out root, out sub);
            root.DeleteSubKeyTree(sub);
        }

        private static void DeleteRegistryValue(string displayPath, string valueName)
        {
            RegistryKey root;
            string sub;
            ParseRegistryPath(displayPath, out root, out sub);
            RegistryKey key = root.OpenSubKey(sub, true);
            if (key == null)
            {
                throw new InvalidOperationException(Lang.RegistryMissing);
            }
            try
            {
                key.DeleteValue(valueName, false);
            }
            finally
            {
                key.Close();
            }
        }

        private static void ParseRegistryPath(string displayPath, out RegistryKey root, out string sub)
        {
            string p = displayPath.Trim();
            if (p.StartsWith("HKCU\\", StringComparison.OrdinalIgnoreCase))
            {
                root = Registry.CurrentUser;
                sub = p.Substring(5);
                return;
            }
            if (p.StartsWith("HKLM\\", StringComparison.OrdinalIgnoreCase))
            {
                root = Registry.LocalMachine;
                sub = p.Substring(5);
                return;
            }
            throw new InvalidOperationException(Lang.RegistryUnknown);
        }

        private static void RunHidden(string file, string args)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = file;
            psi.Arguments = args;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            Process p = Process.Start(psi);
            p.WaitForExit();
            if (p.ExitCode != 0)
            {
                string err = p.StandardError.ReadToEnd();
                if (string.IsNullOrEmpty(err))
                {
                    err = p.StandardOutput.ReadToEnd();
                }
                throw new InvalidOperationException(string.IsNullOrEmpty(err) ? Lang.ExitCode(p.ExitCode) : err.Trim());
            }
        }

        private static void TryRestartExplorer()
        {
            try
            {
                Process[] list = Process.GetProcessesByName("explorer");
                for (int i = 0; i < list.Length; i++)
                {
                    try { list[i].Kill(); }
                    catch { }
                }
                Process.Start("explorer.exe");
            }
            catch
            {
            }
        }
    }
}
