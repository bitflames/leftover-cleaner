using System;

namespace LeftoverCleaner
{
    /// <summary>Scan results fall into four categories shown in the left navigation.</summary>
    internal enum FindingCategory
    {
        File = 0,
        Registry = 1,
        Startup = 2,
        ContextMenu = 3
    }

    /// <summary>Status of one finding: leftover, broken target, still installed, or needs review.</summary>
    internal enum FindingStatus
    {
        Leftover = 0,
        Orphan = 1,
        Installed = 2,
        Review = 3
    }

    /// <summary>An installed application read from the uninstall registry keys.</summary>
    internal sealed class InstalledApp
    {
        public string DisplayName;
        public string Publisher;
        public string InstallLocation;
        public string UninstallString;
        public string DisplayIcon;
    }

    /// <summary>One row in the result list. Nothing is selected until the user checks it.</summary>
    internal sealed class Finding
    {
        public FindingCategory Category;
        public FindingStatus Status;
        public string Software;
        public string Path;
        public string Reason;
        public string Extra;
        public bool Selected;

        public string CategoryText
        {
            get
            {
                switch (Category)
                {
                    case FindingCategory.File: return Lang.CategoryFile;
                    case FindingCategory.Registry: return Lang.CategoryRegistry;
                    case FindingCategory.Startup: return Lang.CategoryStartup;
                    case FindingCategory.ContextMenu: return Lang.CategoryMenu;
                    default: return Category.ToString();
                }
            }
        }

        public string StatusText
        {
            get
            {
                switch (Status)
                {
                    case FindingStatus.Leftover: return Lang.StatusLeftover;
                    case FindingStatus.Orphan: return Lang.StatusOrphan;
                    case FindingStatus.Installed: return Lang.StatusInstalled;
                    case FindingStatus.Review: return Lang.StatusReview;
                    default: return Status.ToString();
                }
            }
        }
    }
}
