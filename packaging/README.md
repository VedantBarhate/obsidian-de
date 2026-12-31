# Install OBSIDIAN on Windows

The MSI targets Windows 11 x64 and includes the .NET 10 Windows Desktop runtime. It installs for the current Windows account into `%LOCALAPPDATA%\Obsidian Desktop` and adds an **OBSIDIAN** Start menu shortcut.

1. Run `Obsidian-0.1.0-win-x64.msi`, then open **OBSIDIAN** from Start.
2. To update, exit OBSIDIAN and run the newer MSI in the same account.
3. To uninstall, exit OBSIDIAN and open **Settings → Apps → Installed apps → OBSIDIAN → Uninstall**. Your wallpaper settings, pinned apps, and recovery records remain in `%LOCALAPPDATA%\Obsidian` for a future install. Scratch files remain under `%TEMP%\Obsidian-Embed-<id>`.

The locally built MSI is unsigned. Windows may report an unknown publisher. A public release still needs the project’s signing certificate and clean-machine validation. The SHA-256 file lets you check a copy against the build that produced it.

## Exit and recovery

Use **Exit** on the OBSIDIAN panel or **Ctrl+Alt+Shift+F11** to return to the Windows desktop. Normal exit detaches embedded Notepad and File Explorer windows. If OBSIDIAN stops responding, use Task Manager to end OBSIDIAN. Windows may destroy embedded windows during a forced stop. On the next launch, **Recovery** offers previously recorded scratch files and folders. Save work in embedded apps before ending OBSIDIAN. See the [desktop guide](../src/Obsidian.Desktop/README.md) for the available controls.

The desktop backdrop covers the primary display. Windows continues to manage the other displays, and OBSIDIAN can control eligible standalone windows on them. Mixed-DPI hosting still needs verification on two displays with different scales.

## Build the installer

Run this from the repository root on Windows using the .NET 10 SDK. The script installs the pinned WiX build tool into the ignored output folder, publishes a self-contained x64 app, includes the runtime licenses, and writes the MSI and checksum to `artifacts\release`. The product version defaults to the desktop project version. Use `-Version` to build an upgrade test package.

```powershell
.\packaging\Build-Release.ps1
```

Rebuild the installer with updated .NET 10 runtime patches for each distributed release. [Microsoft .NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)

## Release validation

The MSI passed the Windows Installer database and per-user component checks. On Windows 11, a fresh install, an upgrade from `0.1.0` to a test `0.1.1` build, downgrade rejection, and uninstall passed in both the default folder and a disposable custom folder. Uninstall removed the old product registration, Start shortcut, and installed files while preserving existing preferences.

Measured on Windows 11 build `26300.10253` with one `1920 × 1080` display at 100% scaling. Launches immediately after a fresh install showed the window in about 3.3 to 7.9 seconds. Repeat launches took about 1.5 to 2 seconds. In a separate run of the self-contained build, four five-second samples starting about 12 seconds after launch ranged from 0 to 0.31% of one logical CPU, with a working set of about 185 MiB. A Windows GPU Engine counter snapshot reported 0% across the sampled OBSIDIAN engines. These are single-machine measurements in Windowed mode.

Regression checks exercised native Files navigation and permissions, saved preferences, independent widgets, Activities search and previews, and switching to hosted File Explorer on .NET 10. Force-stopping the installed app left the Windows shell available and OBSIDIAN could launch again. Clean-machine, mixed-DPI, and multi-monitor validation are still open.
