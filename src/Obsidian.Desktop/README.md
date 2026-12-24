# OBSIDIAN desktop app

Build and run OBSIDIAN from the repository root on Windows 11 x64 using the .NET 9 SDK and Windows Desktop runtime. If an integrated terminal injects incompatible MSBuild tasks, run the same commands from standalone PowerShell.

```powershell
dotnet build .\src\Obsidian.Desktop\Obsidian.Desktop.csproj -c Release
& .\src\Obsidian.Desktop\bin\Release\net9.0-windows\Obsidian.exe
```

## Use the desktop

- Open **Appearance** from the clock panel. **Work area** is the default and leaves space for the Windows taskbar. **Fullscreen** covers the primary display with the backdrop. **Windowed** puts the panel and wallpaper in a resizable OBSIDIAN window.
- In Work area and Fullscreen modes, OBSIDIAN opens with the wallpaper visible and returns to its panel when you switch to another app. Use **Show desktop** on the panel to reveal the wallpaper again. **Appearance** opens over the desktop so you can see wallpaper changes as you make them.
- Choose one of eight accent presets to update selections and keyboard focus throughout OBSIDIAN. Choose a PNG, JPEG, or BMP wallpaper, or select **Use default** for the built-in graphite gradient. Preferences save to `%LOCALAPPDATA%\Obsidian\settings.json`. OBSIDIAN reads a custom wallpaper from its original path and uses the gradient if the image becomes unavailable.
- Select **Exit** or press **Ctrl+Alt+Shift+F11** to close OBSIDIAN. If the shortcut is already in use, **Appearance** shows its status. Launching OBSIDIAN again while it is running leaves the existing desktop session in place.
- Use the OBSIDIAN taskbar button to return to its desktop. The panel and active desktop view use ordinary window ordering, and the passive backdrop stays non-activating. [Windows window positioning](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowpos)

## Launch and switch apps

- Select **Apps** on the top panel, type an app name, and press **Enter**. Use the arrow keys to select another result and **Escape** to close the launcher. **Refresh** checks for Start menu and registered Windows app changes. [Windows app IDs and AppsFolder](https://learn.microsoft.com/en-us/windows/configuration/store/find-aumid)
- Select an app and choose **Pin to dock**. OBSIDIAN saves pins with its other settings. Right-click a dock tile to unpin it or open a new instance where the app supports it.
- Click a running app’s dock tile to switch to it. A group with several windows opens a list of titles. Selecting a minimized window asks Windows to restore it first. If Windows denies foreground activation, the dock shows that outcome.
- Use **Apps → Open file** to browse for a file and open it with its Windows default app. Search text is used to filter the catalog.

The dock appears on the OBSIDIAN desktop surface. Running windows are grouped by app identity or executable where Windows supplies that metadata. Apps hosted by a shared system process may appear as individual windows. The dock refreshes window state while visible. Event-driven window tracking and additional window controls are Stage 3 work.

For a temporary windowed launch, exit the running session and use the command below. The startup override leaves your saved desktop mode in place until you select a different mode in **Appearance**.

```powershell
& .\src\Obsidian.Desktop\bin\Release\net9.0-windows\Obsidian.exe --windowed
```

## Project structure

- `Core` holds appearance preferences and the JSON store. Saves replace the settings file after the new content has been written.
- `Windows` handles backdrop and panel placement, display change notifications, and registration of the exit shortcut.
- `Presentation` contains the WPF windows, wallpaper loading, and shared theme resources. The feasibility prototype remains under `prototype/Obsidian.Stage0`.

## Verification

### Stage 2

On Windows 11, the launcher listed 264 apps on the test machine. Tested search and Enter to launch Notepad, pinning and unpinning, pin persistence across restart, restoring a minimized Notepad window, choosing between two Notepad windows from one dock tile, and opening a local text file through its Windows association. An isolated check verified that Stage 1 settings still load and that launching a missing shortcut returns an unavailable message. The Release build passed with zero warnings and errors.

### Desktop foundation

The Release build passed with zero warnings and errors using SDK `9.0.306`. On Windows build `26300`, tested the clock panel, keyboard focus, mode switching at 100% scale, an accent change and relaunch, duplicate launch, and both exit paths while File Explorer was open. An isolated check verified wallpaper decoding and persistence with a local JPEG, plus reset and recovery from invalid images, missing files, and corrupt settings.

After the wallpaper visibility fix, the app opened with a previously selected PNG still loaded. The desktop expanded to the work area, collapsed to the panel when switching to File Explorer, and reopened through the panel control. A separate rendering check confirmed that the desktop template painted a different image when it loaded the saved PNG. The [Stage 0 desktop checks](../../prototype/Obsidian.Stage0/README.md#remaining-checks-at-the-desktop) for Win+D, taskbar interaction, and a second display scale remain open in the test record.
