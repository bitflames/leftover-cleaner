using System;
using System.Globalization;

namespace LeftoverCleaner
{
    /// <summary>UI text. Chinese is used when Windows UI language is Chinese; otherwise English.</summary>
    internal static class Lang
    {
        public static readonly bool Chinese;

        static Lang()
        {
            string name = CultureInfo.CurrentUICulture.Name;
            Chinese = name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        }

        public static string AppTitle { get { return Chinese ? "残留清理" : "Leftover Cleaner"; } }
        public static string HeaderHint { get { return Chinese ? "先扫描，再勾选。默认不勾选。" : "Scan first, then check items. Nothing is checked by default."; } }
        public static string CategoryAll { get { return Chinese ? "全部" : "All"; } }
        public static string CategoryFile { get { return Chinese ? "卸载残留" : "Uninstall leftovers"; } }
        public static string CategoryRegistry { get { return Chinese ? "注册表残留" : "Registry leftovers"; } }
        public static string CategoryStartup { get { return Chinese ? "开机自启" : "Startup"; } }
        public static string CategoryMenu { get { return Chinese ? "右键扩展" : "Context menus"; } }
        public static string StatusLeftover { get { return Chinese ? "残留" : "Leftover"; } }
        public static string StatusOrphan { get { return Chinese ? "指向已失效" : "Broken target"; } }
        public static string StatusInstalled { get { return Chinese ? "仍安装" : "Installed"; } }
        public static string StatusReview { get { return Chinese ? "需确认" : "Review"; } }
        public static string SelectLeftovers { get { return Chinese ? "勾选残留项" : "Check leftovers"; } }
        public static string AddProtection { get { return Chinese ? "加入保护" : "Protect selected"; } }
        public static string ProtectedList { get { return Chinese ? "保护名单" : "Protected paths"; } }
        public static string ShowInstalled { get { return Chinese ? "同时显示仍安装的自启和右键" : "Also show startup and menus of installed apps"; } }
        public static string SelectAll { get { return Chinese ? "全选" : "All"; } }
        public static string ColCategory { get { return Chinese ? "分类" : "Category"; } }
        public static string ColStatus { get { return Chinese ? "状态" : "Status"; } }
        public static string ColSoftware { get { return Chinese ? "软件" : "Software"; } }
        public static string ColPath { get { return Chinese ? "路径" : "Path"; } }
        public static string ColReason { get { return Chinese ? "原因" : "Reason"; } }
        public static string ColExtra { get { return Chinese ? "补充" : "Details"; } }
        public static string CopyPath { get { return Chinese ? "复制路径" : "Copy path"; } }
        public static string IdleStatus { get { return Chinese ? "尚未扫描。本工具按已安装软件名单对照，不绑定某一台电脑上的特定软件。" : "Not scanned yet. Results are compared with the installed-app list on this PC."; } }
        public static string StartScan { get { return Chinese ? "开始扫描" : "Start scan"; } }
        public static string DeleteChecked { get { return Chinese ? "删除勾选项" : "Delete checked"; } }
        public static string Scanning { get { return Chinese ? "正在扫描..." : "Scanning..."; } }
        public static string ScanLoadApps { get { return Chinese ? "读取已安装软件名单" : "Reading installed apps"; } }
        public static string ScanFiles { get { return Chinese ? "扫描卸载残留目录" : "Scanning leftover folders"; } }
        public static string ScanRegistry { get { return Chinese ? "扫描注册表残留" : "Scanning registry leftovers"; } }
        public static string ScanStartup { get { return Chinese ? "扫描开机自启" : "Scanning startup items"; } }
        public static string ScanMenus { get { return Chinese ? "扫描右键扩展" : "Scanning context menus"; } }
        public static string ScanDone { get { return Chinese ? "扫描完成" : "Scan finished"; } }
        public static string UnknownSoftware { get { return Chinese ? "(未知软件)" : "(Unknown software)"; } }
        public static string ReasonFolder { get { return Chinese ? "目录还在，但已安装软件名单里找不到对应项" : "The folder remains, but no matching installed app was found"; } }
        public static string ReasonPublisherChild { get { return Chinese ? "位于软件厂商目录下，但已安装软件名单里找不到对应项" : "This folder is under a publisher directory, but no matching installed app was found"; } }
        public static string ReasonLooseFile { get { return Chinese ? "程序文件还在，但已安装软件名单里找不到对应项" : "The program file remains, but no matching installed app was found"; } }
        public static string ReasonDotFolder { get { return Chinese ? "用户目录下的隐藏文件夹，已安装软件名单里找不到对应项" : "A hidden folder in the user profile has no matching installed app"; } }
        public static string ReasonStartMenu { get { return Chinese ? "开始菜单快捷方式指向的程序已经不存在" : "The Start menu shortcut points to a program that no longer exists"; } }
        public static string ReasonRegistryKey { get { return Chinese ? "注册表软件键还在，但已安装软件名单里找不到对应项" : "The software registry key remains, but no matching installed app was found"; } }
        public static string ReasonAssociation { get { return Chinese ? "文件关联或协议指向的程序已经不存在" : "The file association or protocol points to a program that no longer exists"; } }
        public static string ReasonClsid { get { return Chinese ? "组件注册还在，但对应的程序文件已经不存在" : "The component is still registered, but its program file no longer exists"; } }
        public static string ReasonRunMissing { get { return Chinese ? "启动项指向的程序已经不存在" : "The startup entry points to a program that no longer exists"; } }
        public static string ReasonStillUsed { get { return Chinese ? "软件仍在安装名单中，或程序仍在 PATH、开始菜单等位置被使用" : "The app is still installed, or the program is still used from PATH or the Start menu"; } }
        public static string ReasonRunLeftover { get { return Chinese ? "启动项还在，但已安装软件名单里找不到对应项" : "The startup entry remains, but no matching installed app was found"; } }
        public static string ReasonStartupFolderMissing { get { return Chinese ? "启动文件夹里的项目指向的程序已经不存在" : "The Startup folder item points to a program that no longer exists"; } }
        public static string ReasonStartupFolderLeftover { get { return Chinese ? "启动文件夹项目还在，但已安装软件名单里找不到对应项" : "The Startup folder item remains, but no matching installed app was found"; } }
        public static string ReasonServiceInstalled { get { return Chinese ? "软件仍在安装名单中，对应服务仍已注册" : "The app is still installed, and the service is still registered"; } }
        public static string ReasonServiceInstalledMissing { get { return Chinese ? "软件仍在安装名单中，但服务指向的程序当前找不到" : "The app is still installed, but the service target cannot be found"; } }
        public static string ReasonServiceLeftover { get { return Chinese ? "服务还在，但已安装软件名单里找不到对应项" : "The service remains, but no matching installed app was found"; } }
        public static string ReasonServiceMissing { get { return Chinese ? "服务指向的程序已经不存在" : "The service points to a program that no longer exists"; } }
        public static string ReasonTaskMissing { get { return Chinese ? "计划任务指向的程序已经不存在" : "The scheduled task points to a program that no longer exists"; } }
        public static string ReasonTaskLeftover { get { return Chinese ? "计划任务还在，但已安装软件名单里找不到对应项" : "The scheduled task remains, but no matching installed app was found"; } }
        public static string ReasonMenuDllMissing { get { return Chinese ? "右键扩展指向的 DLL 已经不存在" : "The context-menu handler points to a DLL that no longer exists"; } }
        public static string ReasonMenuInstalled { get { return Chinese ? "软件仍在安装名单中，右键扩展仍挂着" : "The app is still installed, and the context-menu handler is still registered"; } }
        public static string ReasonMenuLeftover { get { return Chinese ? "右键扩展还在，但已安装软件名单里找不到对应项" : "The context-menu handler remains, but no matching installed app was found"; } }
        public static string ReasonVerbMissing { get { return Chinese ? "右键命令指向的程序已经不存在" : "The context-menu command points to a program that no longer exists"; } }
        public static string ReasonVerbInstalled { get { return Chinese ? "软件仍在安装名单中，右键命令仍挂着" : "The app is still installed, and the context-menu command is still registered"; } }
        public static string ReasonVerbReview { get { return Chinese ? "发现第三方右键命令，请确认是否还需要" : "A third-party context-menu command was found. Confirm whether it is still needed"; } }
        public static string ProtectedSkipped { get { return Chinese ? "受保护路径，已跳过" : "Protected path, skipped"; } }
        public static string Deleted { get { return Chinese ? "已删除" : "Deleted"; } }
        public static string PathMissing { get { return Chinese ? "路径已经不存在" : "The path no longer exists"; } }
        public static string RegistryMissing { get { return Chinese ? "注册表项不存在" : "The registry key does not exist"; } }
        public static string RegistryUnknown { get { return Chinese ? "无法识别的注册表路径" : "Unrecognized registry path"; } }
        public static string NeedProtectSelection { get { return Chinese ? "请先勾选要保留的项。已经在保护名单里的项不会重复添加。" : "Check the items to keep first. Items already protected are not added again."; } }
        public static string NeedDeleteSelection { get { return Chinese ? "请先勾选要删除的项。" : "Check the items to delete first."; } }
        public static string ConfirmDeleteTitle { get { return Chinese ? "确认删除" : "Confirm deletion"; } }
        public static string DeleteResultTitle { get { return Chinese ? "删除结果" : "Delete result"; } }
        public static string ProtectHint { get { return Chinese ? "这些路径及其子目录不会被删除。名单由你自己添加，程序不会预置个人文件夹。主界面的“加入保护”也会写到这里。" : "These paths and their subfolders will not be deleted. Add them yourself. Protect selected on the main window also writes here."; } }
        public static string AddFolder { get { return Chinese ? "添加文件夹" : "Add folder"; } }
        public static string RemoveSelected { get { return Chinese ? "移除所选" : "Remove selected"; } }
        public static string Save { get { return Chinese ? "保存" : "Save"; } }
        public static string Cancel { get { return Chinese ? "取消" : "Cancel"; } }
        public static string PickProtectedFolder { get { return Chinese ? "选择永远不要删除的文件夹" : "Choose a folder that must never be deleted"; } }
        public static string ProtectFileHeader { get { return Chinese ? "# 每行一个保护路径。这些路径及其子目录不会被删除。" : "# One protected path per line. These paths and their children are never deleted."; } }

        public static string CategoryTitle(string key)
        {
            if (key == "file") return CategoryFile;
            if (key == "registry") return CategoryRegistry;
            if (key == "startup") return CategoryStartup;
            if (key == "menu") return CategoryMenu;
            return CategoryAll;
        }

        public static string ScanFailed(string message)
        {
            return (Chinese ? "扫描失败：" : "Scan failed: ") + message;
        }

        public static string Copied(string path)
        {
            return (Chinese ? "已复制路径：" : "Copied path: ") + path;
        }

        public static string CopyFailed(string message)
        {
            return (Chinese ? "复制失败：" : "Copy failed: ") + message;
        }

        public static string ProtectedAdded(int count)
        {
            return Chinese
                ? ("已加入保护名单 " + count + " 条。重新扫描后，这些项不会再出现。")
                : ("Added " + count + " protected path(s). Scan again to hide these items.");
        }

        public static string ProtectSaved(int count)
        {
            return Chinese
                ? ("保护名单已保存，共 " + count + " 条。重新扫描后生效。")
                : ("Protected paths saved: " + count + ". Scan again to apply.");
        }

        public static string Summary(int total, int shown, int leftover, int protectedCount)
        {
            return Chinese
                ? ("共 " + total + " 项，当前显示 " + shown + " 项，其中残留或指向已失效 " + leftover + " 项。保护路径 " + protectedCount + " 条。")
                : (total + " item(s), showing " + shown + ", leftover or broken target: " + leftover + ". Protected paths: " + protectedCount + ".");
        }

        public static string DeletePreview(int count)
        {
            return Chinese
                ? ("将删除 " + count + " 项。此操作不能撤销。\n\n")
                : ("About to delete " + count + " item(s). This cannot be undone.\n\n");
        }

        public static string DeleteResult(int ok, int fail)
        {
            return Chinese
                ? ("成功 " + ok + " 项，失败 " + fail + " 项。\n")
                : ("Succeeded: " + ok + ". Failed: " + fail + ".\n");
        }

        public static string ExitCode(int code)
        {
            return (Chinese ? "退出码 " : "Exit code ") + code;
        }
    }
}
