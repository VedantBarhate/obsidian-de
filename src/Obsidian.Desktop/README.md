# OBSIDIAN desktop app

Build and run OBSIDIAN from the repository root on Windows 11 x64 using the .NET 9 SDK and Windows Desktop runtime. If an integrated terminal injects incompatible MSBuild tasks, run the same commands from standalone PowerShell.

```powershell
dotnet build .\src\Obsidian.Desktop\Obsidian.Desktop.csproj -c Release
& .\src\Obsidian.Desktop\bin\Release\net9.0-windows\Obsidian.exe
```

## Use the desktop

- Open **Appearance** from the clock panel. **Work area** is the default and leaves space for the Windows taskbar. **Fullscreen** covers the primary display with the backdrop and keeps OBSIDIAN controls inside the Windows work area, so they remain usable if the taskbar appears. **Windowed** puts the panel and wallpaper in a resizable OBSIDIAN window.
- In Work area and Fullscreen modes, OBSIDIAN opens with the wallpaper visible. The desktop surface stays expanded when a native app takes focus, so the wallpaper is visible around its window. Use **Hide desktop** to collapse OBSIDIAN to the panel and **Show desktop** to expand it again. **Appearance** opens over the desktop so you can see wallpaper changes as you make them.
- Choose an accent preset or enter a six-digit hex colour in **Appearance → Theme**. Custom colours preview on the desktop as you type. Select **Apply colour** to save it. Dark colours are lightened in the shell when needed for readable focus and text. [Contrast guidance](https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum.html)
- Choose a PNG, JPEG, or BMP wallpaper, or select **Use default** for the built-in graphite gradient. Preferences save to `%LOCALAPPDATA%\Obsidian\settings.json`. OBSIDIAN reads a custom wallpaper from its original path and uses the gradient if the image becomes unavailable.
- Open **Appearance → Layout and widgets** to align the dock left, centre, or right, place widgets on either side, and enable the clock, current-month calendar, or CPU and memory card individually. The resource card samples while it is visible on the desktop. Choices persist across restarts.
- Select **Exit** or press **Ctrl+Alt+Shift+F11** to close OBSIDIAN. If the shortcut is already in use, **Appearance** shows its status. Launching OBSIDIAN again while it is running leaves the existing desktop session in place.
- Use the OBSIDIAN taskbar button to return to its desktop. The panel and active desktop view use ordinary window ordering, and the passive backdrop stays non-activating. [Windows window positioning](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowpos)

## Browse files

- Open **Files** on the top panel to browse inside OBSIDIAN. Use **Places** to open This PC, Home folder, Desktop, Documents, Downloads, or Pictures. Choose a folder with the Windows picker, or type a full folder path and select **Go**. Use **Back**, **Forward**, and **Up** to navigate. The panel remembers the last folder during the session. [Windows known folders](https://learn.microsoft.com/en-us/windows/win32/shell/knownfolderid)
- The folder view uses Windows Explorer list controls, context menus, and default file associations. **Open file** uses the Windows picker. **Open in Explorer** opens the current location for the full Explorer interface, including indexed search. [Explorer Browser API](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nn-shobjidl_core-iexplorerbrowser)

## Launch and switch apps

- Select **Apps** on the top panel, type an app name, and press **Enter**. Use the arrow keys to select another result and **Escape** to close the launcher. **Refresh** checks for Start menu and registered Windows app changes. [Windows app IDs and AppsFolder](https://learn.microsoft.com/en-us/windows/configuration/store/find-aumid)
- Select an app and choose **Pin to dock**. OBSIDIAN saves pins with its other settings. Right-click a dock tile to unpin it or open a new instance where the app supports it.
- Click a running app’s dock tile to switch to it. A group with several windows opens a list of titles. Selecting a minimized window asks Windows to restore it first. If Windows denies foreground activation, the dock shows that outcome.
- Use **Apps → Open file** to browse for a file and open it with its Windows default app. Search text is used to filter the catalog.

The dock appears on the OBSIDIAN desktop surface. Running windows are grouped by app identity or executable where Windows supplies that metadata. Apps hosted by a shared system process may appear as individual windows. Windows events keep the dock and **Windows** panel current as apps open, close, or change state. [Win32 event hooks](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwineventhook)

## Use Activities

- Select **Activities** on the top panel or press **Ctrl+Alt+Space** when the shortcut is available. Type a window title or app name, use the arrow keys to select a result, and press **Enter** to switch. **Escape** closes the overview. **Window controls** opens the controls for the selected standalone window.
- The selected window gets a live preview when Windows can supply one. Minimized windows and hosted tabs stay selectable by title and icon. **App grid** opens the searchable installed-app grid with the same launch and pin actions as **Apps**. Press **Escape** from the grid to return to your Activities search. [Windows DWM thumbnails](https://learn.microsoft.com/en-us/windows/win32/dwm/thumbnail-ovw)
- Open **All windows** and choose **New group**. Use **Assign to group** on a selected window, then choose the group in the filter to see its assigned windows. The same filter menu lets you rename or delete the current group. Groups and assignments last for the current OBSIDIAN session. Switching groups filters the overview and leaves native windows on their Windows desktops. [Windows virtual desktop API](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nn-shobjidl_core-ivirtualdesktopmanager)

## Use the system panel

- Open **System** on the top panel. **Quick settings** shows battery charge and power source where available, network connectivity as reported by Windows, and CPU and physical memory usage. Resource readings refresh while the panel is open. **Task Manager** opens the native tool for more detail. [Windows network connectivity](https://learn.microsoft.com/en-us/windows/win32/api/netlistmgr/nf-netlistmgr-inetworklistmanager-getconnectivity)
- Adjust **Output volume** or use **Mute** for the default Windows playback device. Use **Sound settings** to change outputs, **Network settings** to configure Wi-Fi, and the **Bluetooth**, **Display**, and **Power settings** links for their respective Windows pages. **Lock Windows** asks for confirmation before locking the session. [Core Audio endpoint controls](https://learn.microsoft.com/en-us/windows/win32/coreaudio/endpoint-volume-controls), [Windows Settings pages](https://learn.microsoft.com/en-us/windows/apps/develop/launch/launch-settings)
- A number next to **System** shows unread OBSIDIAN notices. Open **Notifications** to see the current session’s dock updates, app and window errors, low battery warnings, or workspace recovery notices. Use **Clear history** to dismiss them. Use **Win+N** for Windows app notifications. Access to those notifications requires a package capability and Windows user consent. [Windows notification listener requirements](https://learn.microsoft.com/en-us/windows/apps/design/shell/tiles-and-notifications/notification-listener)

## Manage windows

- Open **Windows** from the top panel or choose **Window controls** from a running app’s dock menu. Select a window to switch to it, minimize, maximize, restore, or close it. **Close window** lets the app show its own save or confirmation prompt. [Windows close requests](https://learn.microsoft.com/en-us/windows/win32/winmsg/wm-close)
- To move a restored window, enter its X and Y position in Windows desktop pixels and select **Move**. To resize it, enter its width and height in pixels and select **Resize**. **Snap left** and **Snap right** position the window in the current monitor’s work area. Some apps enforce minimum sizes or restrict positioning.
- If an app has a dialog open, use **Switch to** to reach it. Finish the dialog before changing the window’s position or state.

## Use the in-app workspace

- Select **Notepad** or **File Explorer** in **Apps** and choose **Open inside OBSIDIAN**. The dock opens or returns to the same workspace tab for these apps. Other installed apps use **Open in Windows**.
- Switch between the two apps using their workspace tabs or dock tiles. **Close app** lets the app prompt to save files. **Detach app** returns the selected window to the Windows desktop. Normal exit detaches all workspace windows and leaves their apps open. Finish any open app dialog before switching tabs, detaching it, or exiting OBSIDIAN.
- Notepad starts with an empty temporary text file, and File Explorer opens a temporary folder. Use **Save As** for a permanent Notepad document. If Notepad adds the scratch file to an existing window, open the named scratch file in a fresh Notepad window and select **Retry attachment**. You can find the file under `%TEMP%\Obsidian-Embed-<id>`.

Native hosting is experimental. Some app dialogs use their own Windows windows. After an unexpected exit, **Recovery** can reopen recorded scratch files and folders. An abrupt exit can destroy a hosted window and lose its unsaved edits. The probe and desktop share the [window hosting code](../Obsidian.WindowHosting/EmbeddedWindow.cs). [Windows window-parenting documentation](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setparent)

For a temporary windowed launch, exit the running session and use the command below. The startup override leaves your saved desktop mode in place until you select a different mode in **Appearance**.

```powershell
& .\src\Obsidian.Desktop\bin\Release\net9.0-windows\Obsidian.exe --windowed
```

## Project structure

- `Core` holds settings, workspace recovery, and session notifications.
- `Windows` handles native window controls and previews, desktop placement, global shortcuts, and system status and controls.
- `Presentation` contains the WPF windows, wallpaper loading, and shared theme resources. The feasibility prototype remains under `prototype/Obsidian.Stage0`.

## Verification

### Stage 6

On Windows 11, browsed disposable folders inside OBSIDIAN, navigated back, forward, and up, opened a file association, and renamed a test file using the native view. Verified that Windows refused to rename a locked file, denied browsing an access-restricted folder, and reported a missing folder. Reopening **Files** returned to the last successful location. Tested custom accent validation, live contrast adjustment and discarding a preview, dock and widget placement, independent widget toggles, and persistence across restart. Older settings loaded with the new widgets off. The Release build passed with zero warnings or errors.

### Stage 5

On Windows 11, verified that the System panel reports battery and network status, samples CPU, and shows physical memory use. Tested volume and mute against the default audio endpoint and restored the original settings afterward. A stale endpoint ID was rejected, and the Sound link opened the correct Windows Settings page. Simulated a missing output, a batteryless system, and a denied audio action to verify the fallback messages. Checked the lock confirmation and cancel path, the unread badge from an actual pin operation, and clearing notification history. The Release build passed with zero warnings or errors.

### Stage 4

On Windows 11, tested the global shortcut, title search, arrow-key selection, Enter to switch, and Escape to dismiss. Confirmed a live DWM preview using a disposable window with a distinct colour. A minimized window stayed selectable and restored on switch, and closing a window removed it from Activities. Verified the app grid, returning to the same search, and switching to a hosted File Explorer tab. Tested creating, assigning, switching, renaming, and deleting groups with two native windows. Both windows retained their original Windows desktop IDs. The Release build passed with zero warnings or errors.

### Stage 3

On Windows 11, a disposable window was detected and removed through live Windows events. Verified moving, resizing, snapping in both directions, minimizing, maximizing, restoring, graceful close, and safe handling of a window that had already closed. In the **Windows** panel, the test window showed its own confirmation dialog on close, and OBSIDIAN blocked snapping while the dialog was open. Stopping a disposable host process destroyed its embedded Notepad window. A separate test verified that recovery retains recorded scratch locations after an unexpected exit and clears them on normal detach. Mixed-DPI hosting still needs a test on displays with different scale settings.

### In-app workspace

On Windows 11, Notepad and File Explorer ran inside the main app. Verified typing in Notepad and opening its Save As dialog, navigating to a subfolder in Explorer, switching between both workspace tabs, resizing the workspace between Fullscreen and Windowed, detaching Explorer, and retaining an unsaved Notepad edit after normal OBSIDIAN exit. On this machine Notepad reused an existing window during a second launch. Opening the scratch document in a fresh window let **Retry attachment** complete while the existing window stayed separate.

### Stage 2

On Windows 11, the launcher listed 264 apps on the test machine. Tested search and Enter to launch Notepad, pinning and unpinning, pin persistence across restart, restoring a minimized Notepad window, choosing between two Notepad windows from one dock tile, and opening a local text file through its Windows association. An isolated check verified that Stage 1 settings still load and that launching a missing shortcut returns an unavailable message. The Release build passed with zero warnings and errors.

### Desktop foundation

The Release build passed with zero warnings and errors using SDK `9.0.306`. On Windows build `26300`, tested the clock panel, keyboard focus, mode switching at 100% scale, an accent change and relaunch, duplicate launch, and both exit paths while File Explorer was open. An isolated check verified wallpaper decoding and persistence with a local JPEG, plus reset and recovery from invalid images, missing files, and corrupt settings.

After the wallpaper visibility fix, the app opened with a previously selected PNG still loaded. The desktop expanded to the work area and the panel control collapsed and reopened it. A separate rendering check confirmed that the desktop template painted a different image when it loaded the saved PNG. The [Stage 0 desktop checks](../../prototype/Obsidian.Stage0/README.md#remaining-checks-at-the-desktop) for Win+D, taskbar interaction, and a second display scale remain open in the test record.
