# Leftover Cleaner

[中文](README_ch.md)

The program follows the Windows display language. Chinese Windows shows Chinese; other systems show English.

A general Windows leftover checker. It compares folders, registry keys, startup items, and context-menu entries with the installed-app list on the current PC, then lets you review and delete selected items.

It is not tied to software removed from one machine, and it does not hardcode any personal folders.

## What it checks

- **Uninstall leftovers**: a program folder is still present, but the matching app is gone from the uninstall list
- **Registry leftovers**: a software key remains, or a file association / component points to a program that no longer exists
- **Startup**: Run entries, Startup folders, services, and scheduled tasks
- **Context menus**: Explorer context-menu handlers and their DLLs

## Usage

1. Run `dist\LeftoverCleaner.exe`
2. Accept the administrator prompt
3. Click **Start scan** in the lower-right corner
4. Categories are listed vertically on the left. Click one to show only that group on the right
5. Check the items you want to delete. Nothing is checked by default. **All** in the first column header applies only to the current category
6. Right-click the path column to copy a path
7. Click **Delete checked**. Deletion starts only after confirmation
8. If an item should stay, check it and click **Protect selected**

Status labels:

- **Leftover**: a folder, registry key, or startup item remains, but no matching installed app was found
- **Broken target**: a shortcut, file association, startup item, or context-menu entry remains, but the program file it points to is gone
- **Installed**: the app is still installed; only its startup item or context menu is listed
- **Review**: the result cannot be judged automatically and needs a manual check

Tools such as ffmpeg are often unpacked and added to PATH, so they never appear in the uninstall list. The scan treats programs still reachable from PATH, App Paths, or the Start menu as in use, so they are not marked as leftovers.

Add protected paths in the app. They are saved to the current user's `AppData\Roaming\LeftoverCleaner\protected-paths.txt`.

## Requirements

- Windows 10 or Windows 11
- The built-in .NET Framework 4
- No extra install of Python, Node.js, or Visual Studio

## Build

Without the .NET SDK, double-click `build.cmd` in the project root. It uses the built-in `csc.exe` and writes `dist\LeftoverCleaner.exe`.

To change the icon, replace `src\app.ico` and run `build.cmd` again. You can also place a new `app.ico` next to `LeftoverCleaner.exe`; the window prefers that file.

With the .NET SDK, you can also run this in the `src` folder:

```
dotnet build -c Release
```

## Layout

```
src\          Source files and the application manifest
build.cmd     Builds the program with the built-in compiler
dist\         Build output, not stored in version control
```

## License

[MIT](LICENSE)
