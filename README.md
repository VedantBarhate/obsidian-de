# OBSIDIAN

OBSIDIAN is a native desktop environment in development for Windows 11 x64. It runs alongside Explorer as a regular Windows app. The planned workflow draws on GNOME and uses OBSIDIAN's own visual design. Exiting OBSIDIAN returns you to the Windows desktop with your apps still open.

## Project status

The [Stage 1 desktop foundation](src/Obsidian.Desktop/README.md) is runnable. It includes the backdrop, clock panel, appearance settings, and emergency exit. The launcher and dock are planned for Stage 2.

Build and run from PowerShell at the repository root with the .NET 9 SDK and Windows Desktop runtime installed.

```powershell
dotnet build .\src\Obsidian.Desktop\Obsidian.Desktop.csproj -c Release
& .\src\Obsidian.Desktop\bin\Release\net9.0-windows\Obsidian.exe
```

## Project documents

- [Project brief](Obsidian_DE_Project.md) covers the scope, architecture, and MVP acceptance tests.
- [Development roadmap](Obsidian_DE_Roadmap.md) defines the stages, deliverables, and Windows checks for each stage.
- [Stage 0 prototype guide](prototype/Obsidian.Stage0/README.md) records the native window feasibility results and remaining desktop checks.
