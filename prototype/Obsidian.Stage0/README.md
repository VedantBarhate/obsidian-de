# OBSIDIAN Stage 0 prototype

This prototype exercises native window placement, switching, and safe exit. It opens a plain backdrop and a separate control window in the existing Windows session. File Explorer, the taskbar, and Windows shortcuts remain managed by Windows.

## Build and run

Use Windows 11 x64, a .NET 9 SDK, and the .NET 9 Windows Desktop runtime. Run these commands from the repository root in PowerShell.

```powershell
dotnet build .\prototype\Obsidian.Stage0\Obsidian.Stage0.csproj -c Release
& .\prototype\Obsidian.Stage0\bin\Release\net9.0-windows\Obsidian.Stage0.exe
```

The backdrop starts in the primary monitor's work area. Select **Cover the full primary display** to test fullscreen bounds. Launch Notepad and File Explorer from the control window, then select **Refresh windows**. The list reports each eligible window's state and its position relative to the backdrop in the Windows window order. These readings describe window order and state. Visual checks still matter for desktop and taskbar interactions.

Select a window to activate, move, resize, minimize, maximize, or restore it. **Move** puts a restored window in the top-left of its monitor's work area. **Resize** requests half that area's width and height. Windows and the target app can constrain either action. **Activate** attempts to restore a minimized window before requesting focus and reports the observed outcome.

Use **Exit OBSIDIAN** or **Ctrl+Alt+Shift+F11** to close the prototype. If Windows cannot register the shortcut, the control window reports that and keeps the exit button available. Windows delivers the shortcut even when another app has focus, and the prototype's message loop handles it. A hung prototype can be ended by selecting only its process in Task Manager. [Windows hotkey documentation](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey)

## Windows test record

Tested on Windows build `26300.10253` x64 in a non-elevated session, with a `1920 × 1080` primary display at 100% scaling and .NET SDK `9.0.306`. The Release build produced zero warnings and zero errors.

| Check | Observed result |
| --- | --- |
| App launch and discovery | The launch buttons opened Notepad and File Explorer. Refresh found both, including an Explorer window that was already open before OBSIDIAN started. |
| Work-area and fullscreen layering | Native window order placed the test Notepad and File Explorer above the `1920 × 1032` work-area backdrop and the `1920 × 1080` fullscreen backdrop. |
| Native window operations | Activated, moved, resized, minimized, and restored both test windows. Also maximized and restored Notepad. Windows granted foreground activation for the tested switches. |
| Alt+Tab | Switched from Notepad to the OBSIDIAN controls and back to the native editor with both work-area and fullscreen backdrops. |
| Normal exit | The control window closed with both launched apps and the unsaved test text in Notepad still open. |
| Emergency exit | The shortcut closed OBSIDIAN with the test Notepad editor focused. Its unsaved text and the File Explorer window stayed open. |
| Forced termination | Terminated only the fullscreen prototype process. Explorer stayed running and the two test windows, including Notepad's unsaved text, survived. |

### Remaining checks at the desktop

1. At 100% scale, click an exposed part of the backdrop while a native app is in focus. Show the desktop with Win+D and return with Win+D. Verify that the native windows and the OBSIDIAN controls remain accessible. The computer-use skill leaves Windows-key shortcuts for manual testing.
2. Use the native taskbar to switch between Notepad and File Explorer in both backdrop modes. Check taskbar access again after normal exit and forced termination.
3. Repeat the layering and window-control checks at a second Windows display scaling setting, such as 125%, then restore the original scale. The automated window testing session could not access the display scaling control.

## Toolkit decision

C# and WPF are the starting choice for Stage 1. On the tested machine, WPF could host the two shell windows and call the documented Win32 APIs needed to control real applications. Keep native window operations separate from the shell UI, and use the remaining desktop checks to decide whether the first production backdrop should default to the work area or the full display.
