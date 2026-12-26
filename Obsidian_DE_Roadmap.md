# OBSIDIAN development roadmap

This roadmap turns the [project brief](Obsidian_DE_Project.md) into stages that can be built and verified one at a time. Stages 0–3 make up the MVP. For each stage, build the listed deliverable, exercise it on Windows 11, and record the results and known limitations before starting the next stage.

OBSIDIAN runs as a standard-user Windows 11 x64 application alongside Explorer. Windows continues to render the actual application windows. Returning to the Windows desktop with open apps and unsaved work intact is an acceptance check at every stage that changes the session.

## Stage 0 — Prove native window coexistence

Start with a disposable C#/.NET and WPF prototype with a small Win32 integration layer. Test on one monitor in a standard Windows account. Use the results to decide whether to keep WPF for the MVP or evaluate the brief's Rust and Qt/QML option.

1. **Prove layering.** Open a plain borderless backdrop and separate prototype controls. Launch Notepad and File Explorer through Windows and verify that both real windows appear above the backdrop. Include an app that was already open before OBSIDIAN started. Exercise desktop clicks, Alt+Tab, Win+D, maximize and restore, and native taskbar access. Try the prototype at two display scaling settings.
2. **Prove window control.** Find both apps in a basic title list. Switch, move, resize, minimize, and restore them from the prototype. If Windows denies foreground activation, show the actual outcome and keep the list usable.
3. **Prove return to Windows.** Try the visible exit action and emergency keyboard shortcut with a native app in focus. Force-close only OBSIDIAN with an unsaved Notepad document open. Verify that the Windows desktop and taskbar are accessible and the document is still open. Record results for normal exit, the shortcut, and process termination individually.

**Deliverable.** A runnable prototype, a short Windows test record, and a toolkit decision. The test record captures the Windows build, scaling settings, observed layering, focus restrictions, and any taskbar limitations.

**Pass check.** Both apps can be used and managed above the backdrop, and all tested exit paths return control to Windows. If fullscreen layering fails, test a work-area layout that leaves the native taskbar accessible. Document any remaining scope tradeoff before building the desktop foundation.

## Stage 1 — Build the desktop foundation

Create the production app structure with separate presentation, desktop state, and Windows integration. Build the fullscreen backdrop, windowed troubleshooting mode, top panel with date and time, wallpaper, and visible exit action. Add single-instance handling, the emergency shortcut, and shared dark theme tokens with accent presets.

**Deliverable.** A desktop session that can start, exit, and restart cleanly.

**Pass check.** The backdrop and controls behave as established in Stage 0. Wallpaper and accent selections persist across restart, accent changes update OBSIDIAN controls immediately, keyboard focus is visible, and both exit paths still work.

## Stage 2 — Add the application launcher and dock

Discover apps from Start menu shortcuts and supported packaged-app entries. Add search, icons, favourites, and Windows application activation. Show pinned apps and detected running windows in the dock, with active and minimized states. Open files through Explorer or their default Windows apps.

**Deliverable.** A launcher and dock that work with installed Windows apps.

**Pass check.** Find and launch existing apps by name, switch to a running window, pick between two windows from the same app, and reopen OBSIDIAN with favourites still in place. Open a local file through its Windows association and verify that a missing app entry produces a clear error.

## In-app workspace milestone

Use the native hosting probe to integrate File Explorer and Notepad into the OBSIDIAN desktop. Give each app a workspace tab and a dock entry. Start only a fresh window for the workspace and let users detach it to the Windows desktop. Keep the regular launch path available for apps outside the supported set.

**Pass check.** Launch from Apps and the dock, type in Notepad, open a folder in Explorer, and switch tabs without losing state. Detach or exit with the native windows still available. Verify recovery and compatibility with additional apps before expanding the supported set.

## Stage 3 — Complete native window management

Keep the window list current through Windows events. Add move, resize, minimize, maximize, restore, graceful close, and basic snapping for eligible windows. Check window identity before acting, and handle focus restrictions, DPI and monitor work area, modal dialogs, and windows that close between listing and selection.

**Deliverable.** The OBSIDIAN MVP with fullscreen desktop, launcher, dock, file access, and everyday window controls.

**Pass check.** Run the MVP acceptance tests in the project brief on Windows 11, including startup, real app launch and control, appearance and preference persistence, file access, exit, failure recovery, and feedback for unavailable operations. Confirm that a graceful close lets the native app display its own unsaved-work prompt.

## Stage 4 — Add Activities and evaluate workspaces

Build the keyboard-accessible Activities overview with a search field, window titles and icons, and access to the app grid. Add previews where supported, with title and icon available in every case. Test workspace capabilities independently. Use named groups in Activities if supported Windows APIs cannot provide the intended switching workflow.

**Deliverable.** An Activities overview with the workspace behavior established by testing.

**Pass check.** Search, select, and switch between windows from the keyboard. A window with an unavailable preview is still selectable. Test assignment and switching against the workspace behavior the UI offers.

## Stage 5 — Add system controls and notifications

Add battery, connectivity, and audio status, followed by supported quick settings. Use Windows Settings links for controls that OBSIDIAN cannot offer directly. Add OBSIDIAN's own notifications and resource indicators. Introduce Windows application notifications only where access is supported and authorized.

**Deliverable.** A system panel with working controls and clear fallbacks.

**Pass check.** Each control reflects real system state and reports its actual outcome. Test unavailable hardware, permissions, Settings fallbacks, and confirmation for power actions.

## Stage 6 — Expand files, widgets, and customization

Start from the Explorer integration and add a custom file manager if it improves the workflow. Add independently configurable widgets, custom accent selection with a live preview, and desktop layout options.

**Deliverable.** Expanded desktop customization and file access.

**Pass check.** Widget and theme choices survive restart, disabled widgets stay inactive, and custom accents preserve readable text and keyboard focus. If a custom file manager ships, verify its file operations on disposable files and test locked files and permission errors.

## Stage 7 — Validate and package the first release

Exercise multi-monitor and mixed-DPI setups, crash and hang recovery, upgrades, and clean uninstall. Measure startup time, idle CPU, memory and GPU use, and responsiveness against targets informed by the prototype baseline. Package the Windows x64 release and document installation, exit, recovery, and known limitations.

**Deliverable.** A distributable Windows release with measured performance and documented compatibility.

**Pass check.** Install and use the packaged build on a clean Windows 11 setup. Repeat the MVP and recovery checks, then verify upgrade and uninstall behavior.

## First development step

Start with Stage 0, step 1. The first build should show the OBSIDIAN backdrop and two native Windows apps together. Use that result to guide the window controls and recovery work in steps 2 and 3.
