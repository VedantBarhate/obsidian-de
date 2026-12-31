# OBSIDIAN

OBSIDIAN is a native desktop environment in development for Windows 11 x64. It runs alongside Explorer as a regular Windows app. The planned workflow draws on GNOME and uses OBSIDIAN's own visual design. Exiting OBSIDIAN returns you to the Windows desktop with your apps still open.

## Project status

The [desktop app](src/Obsidian.Desktop/README.md) includes a wallpaper, configurable widgets, an app launcher, a dock, and a **Windows** panel. **Files** hosts the native Windows folder view. **Activities** brings together open windows, live previews, named window groups, and the app grid. **System** shows battery, network, audio, resource usage, and OBSIDIAN notifications. The experimental in-app workspace hosts Notepad and File Explorer in tabs inside OBSIDIAN.

The Windows x64 installer bundles the .NET Desktop runtime. See the [installation guide](packaging/README.md) for install, upgrade, uninstall, and release build instructions.

To build and run from source, use the .NET 10 SDK in PowerShell at the repository root.

```powershell
dotnet build .\src\Obsidian.Desktop\Obsidian.Desktop.csproj -c Release
& .\src\Obsidian.Desktop\bin\Release\net10.0-windows\Obsidian.exe
```

## Project documents

- [Project brief](Obsidian_DE_Project.md) covers the scope, architecture, and MVP acceptance tests.
- [Development roadmap](Obsidian_DE_Roadmap.md) defines the stages, deliverables, and Windows checks for each stage.
- [Stage 0 prototype guide](prototype/Obsidian.Stage0/README.md) records the native window feasibility results and remaining desktop checks.
