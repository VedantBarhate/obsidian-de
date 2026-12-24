# OBSIDIAN — Desktop Environment for Windows

**Project specification and implementation guide**

**Project and desktop environment name:** OBSIDIAN

**Target platform:** Windows 11, initially x64  
**Project type:** Native Windows desktop application / alternative desktop shell  
**Approach:** Custom desktop environment with a GNOME-inspired workflow and an original visual identity  
**Visual direction:** Dark-first, monochromatic surfaces with user-selectable accent colours  
**Status:** Proposed design; implementation and technical feasibility testing pending

> This document defines the proposed project, its requirements, system architecture, implementation instructions, milestones and acceptance criteria. It is intended to be used as a development brief for a developer or coding agent.

---

## 1. Project overview

Develop OBSIDIAN, an alternative desktop environment for Windows that provides the experience of using a Linux-style desktop environment while retaining the existing Windows operating system, installed applications, files, drivers and system services.

OBSIDIAN must launch as a normal Windows application. Once opened, it presents a fullscreen desktop surface with its own application launcher, top panel, dock, workspaces, notifications, system controls and window-management features. Users can work with their actual installed Windows applications and return to the original Windows desktop whenever they exit the environment.

GNOME is the primary reference for the interaction model: the Activities overview, application grid, dynamic workspaces, keyboard-driven navigation and minimal desktop layout. The project will implement its own Windows-native desktop shell, rather than porting GNOME Shell, Mutter or their dependencies.

### Core workflow

1. The user launches OBSIDIAN from a Windows executable.
2. The desktop environment opens in fullscreen mode.
3. The user opens an existing Windows application, such as Notepad, VS Code, File Explorer or a browser.
4. The native application appears above the custom desktop surface and can be managed through the custom dock, overview and workspace interface.
5. The user accesses system controls, files and other Windows features through the new environment.
6. The user exits the environment and returns to the existing Windows desktop.

No Linux distribution, virtual machine, WSL instance, guest operating system or application emulation is required.

## 2. Objectives

- Provide a coherent alternative desktop experience for Windows with a distinctive dark-first identity and configurable accent colours.
- Preserve the existing Windows shell and system configuration.
- Launch and manage actual Windows applications with native Windows rendering.
- Provide a GNOME-inspired, keyboard-friendly workflow.
- Maintain low idle CPU, memory and GPU overhead.
- Allow components and visual settings to be customized independently.
- Provide a reliable exit and recovery mechanism.
- Use documented Windows APIs wherever practical.
- Establish an extensible architecture for future desktop features.

## 3. Scope and constraints

### In scope

- Fullscreen desktop surface and alternative shell UI.
- Application discovery, launching and switching.
- Native window enumeration, arrangement and management.
- Activities overview, dock and virtual workspace features.
- Windows filesystem access and file management.
- System status, selected system controls and notifications.
- Themes, widgets, keyboard shortcuts and user preferences.
- Session lifecycle, state recovery and packaging.

### Out of scope

- Replacing the Windows operating system, kernel, drivers or compositor.
- Modifying the default Windows login shell or permanently replacing Explorer.
- Porting actual GNOME source code, running Linux binaries or maintaining a GNOME extension compatibility layer.
- WSL, Linux instances, virtual machines, Wine or remote-desktop streaming as runtime dependencies.
- Reimplementing a network stack, filesystem implementation, process scheduler or hardware drivers.
- Creating exact copies of other desktop products or using their assets without appropriate permission.
- Replacing Windows security dialogs, authentication, secure desktop or lock screen enforcement.

### Non-intrusive design requirements

- Explorer must remain the configured Windows shell and continue running.
- The custom desktop must be a user-launchable application, not a required login component.
- The desktop backdrop should be positioned below the native application windows. It must not remain always-on-top and obstruct them.
- Do not require administrator privileges for ordinary use.
- Do not modify Winlogon shell registry values, disable DWM, kill Explorer or depend on injected code in other processes.
- Prefer reversible layout and visibility changes. If the taskbar cannot be controlled through a sufficiently reliable method, leave it accessible and adapt the custom UI.
- Preserve Windows system shortcuts and secure interfaces where necessary. Provide an independent emergency exit route.
- Never terminate unrelated Windows processes, discard unsaved work or move users' files as part of shutdown or recovery.

## 4. System architecture

```text
                             USER
                               |
                      OBSIDIAN App (.exe)
                               |
        +----------------------+-----------------------+
        |                   Desktop UI                 |
        |       Desktop backdrop | Top panel | Dock    |
        |       Activities       | Apps grid | Widgets |
        |       Settings         | Workspaces           |
        +----------------------+-----------------------+
                               |
                    Desktop Core and State
        +----------------------+-----------------------+
        | Application service  | Window service        |
        | Workspace service    | System controls       |
        | Session / recovery   | Settings / theming    |
        | Event dispatcher     | File / search service |
        +----------------------+-----------------------+
                               |
                    Windows Integration Layer
                      Win32 | WinRT | COM
                               |
        +----------------------+-----------------------+
        |                  Windows 11                  |
        | Explorer | DWM | Native apps | System APIs  |
        | Windows filesystem | Drivers | Services     |
        +----------------------+-----------------------+
                               |
                            Hardware
```

The desktop UI and native Windows application windows participate in the same Windows user session. Windows Desktop Window Manager (DWM) remains responsible for compositing the final screen. The custom environment coordinates real windows through operating-system APIs; it does not need to render every application into the shell's own process or stream its contents.

### Window layering

```text
Top of screen / Z-order
  Custom panels or overview, when active
  Native Windows application windows
  Custom fullscreen desktop backdrop
  Original Windows desktop / Explorer
Bottom of screen / Z-order
```

This is the intended arrangement, not a guarantee that all applications or system overlays can be kept within it. Modal dialogs, fullscreen applications, elevated applications, taskbar behavior and focus restrictions must be tested on real Windows installations. The shell must not attempt to override Windows security boundaries.

### Layer responsibilities

| Layer | Responsibility |
|---|---|
| Presentation | UI layout, animations, menus, visual components, accessibility and user interaction |
| Desktop core | Application state, session lifecycle, window and workspace coordination |
| Platform integration | Windows-specific APIs, event subscriptions, capability checks and error handling |
| Persistence | User preferences, themes, pinned items and optional layout metadata |
| Recovery | Restore transient changes and provide safe exit when normal operation fails |

Keep Windows-specific implementation details out of presentation components. UI bindings should call typed desktop services rather than directly manipulate operating-system state.

## 5. Functional requirements

### 5.1 Desktop shell

- Fullscreen desktop backdrop with configurable wallpaper.
- Windowed mode for development and troubleshooting.
- Custom desktop context menu and user-configurable layouts.
- Multiple monitor support as a later milestone.
- Exit, restart and minimize actions accessible through the UI and an emergency keyboard shortcut.
- Preserve original Windows desktop access.

### 5.2 Top panel and quick settings

- Clock, date, calendar and system-status indicators.
- Battery and charging state, network connectivity and audio status.
- Quick settings toggles and controls for supported system capabilities.
- Volume/mute, audio output selection, brightness where supported, and power actions.
- Wi-Fi and Bluetooth controls where documented APIs and permissions permit.
- Open the appropriate native Windows Settings page as a fallback when a feature cannot be controlled directly.
- Confirm operations that interrupt the system, such as shutdown or restart.

### 5.3 Application launcher

- Discover installed desktop applications and supported packaged applications.
- Read existing Start menu shortcuts and use supported Windows shell/application enumeration interfaces.
- Search by name, category and other available metadata.
- Display the application's original icon, name and launch information.
- Pin, unpin and save favourite applications.
- Launch applications using Windows-supported activation and shortcut handling.
- Handle missing shortcuts and unavailable executables without crashing.
- Avoid executable crawling across entire drives as the default discovery mechanism.

### 5.4 Dock / taskbar

- Show pinned applications and detected running windows.
- Indicate running, active and minimized states.
- Launch an application or activate an existing window on click.
- Group multiple windows belonging to the same application where appropriate.
- Display window names and optional previews.
- Offer supported minimize, restore and close actions.
- Allow customizable dock position, size, visibility and appearance.
- First implement reliable text/icon-based window switching; previews are a later enhancement.

### 5.5 Window manager

- Enumerate eligible real Windows application windows.
- Identify windows by native handle (HWND) and associate them with processes/applications.
- Track creation, destruction, title changes, visibility, movement, focus and minimized state.
- Move, resize, minimize, maximize, restore and request graceful window closure.
- Support snapping layouts, keyboard navigation and reasonable window placement.
- Respect minimum window sizes, DPI scaling and monitor work areas.
- Exclude the shell's own surfaces, hidden helper windows and secure/system windows from ordinary window lists.
- Avoid forcing input or foreground focus when Windows prevents it.
- Handle application-specific failures without affecting other windows.

Use Windows' existing native window rendering. A captured thumbnail can be useful in the Activities overview, but captured video must not be the primary mechanism for using native applications.

### 5.6 Activities overview

- Open an overview with all eligible running windows and a search field.
- Provide application switching, workspace switching and access to the application grid.
- Show window title, icon and optional live thumbnail when technically supported.
- Allow users to close or move eligible windows via explicit actions.
- Close the overview when an application is selected.
- Degrade gracefully to an icon/title list if a preview is unavailable.
- Keep keyboard navigation and accessibility available.

### 5.7 Workspaces

- Support named workspaces and switching between them.
- Display the windows associated with each workspace.
- Allow users to move eligible windows between workspaces.
- Initially evaluate documented Windows virtual-desktop APIs and their limitations.
- If the supported APIs cannot implement the intended workflow, provide an explicitly limited app-managed grouping feature or defer full workspace support.
- Never make undocumented virtual-desktop interfaces a mandatory MVP dependency.
- Keep a recoverable record of any visibility or placement changes the application makes.
- Do not claim complete Windows virtual desktop integration until validated.

### 5.8 File manager and search

- Provide access to existing Windows drives, Documents, Downloads and user folders.
- Support listing, navigation, sorting, searching and opening files with their associated applications.
- Use native Windows Explorer and native dialogs for the first release if needed.
- Add a custom file manager after core desktop/window management is stable.
- Support create, rename, copy, move and delete with appropriate confirmations and error handling.
- Respect user permissions, read-only files, network availability and locked files.
- Do not bypass NTFS access controls.
- Use existing indexing capabilities where practical and avoid expensive continuous disk scanning.

### 5.9 Notifications

- Provide notifications generated by the desktop environment itself.
- Investigate supported Windows notification access and any required user consent.
- Integrate Windows application notifications only where supported and authorized.
- Do not intercept private notifications through unsupported hooks.
- Show native Windows notification controls as a fallback when complete integration is unavailable.

### 5.10 System monitor and widgets

- Display CPU, memory, GPU, storage and network statistics where available.
- Include clock, calendar, system resources and optional weather or other widgets.
- Use efficient polling or platform events, with configurable update intervals.
- Widgets must be independently configurable and must not block the desktop session.
- Avoid network-dependent widgets unless the user explicitly enables them.

### 5.11 Theme and customization

OBSIDIAN is a **dark-first** desktop environment. The default visual identity is deep obsidian black, charcoal and graphite, with high-contrast text and a single configurable accent colour. Dark surfaces must remain consistent across the desktop, top panel, dock, launcher, Activities overview, workspaces, quick settings, notifications, file manager, widgets, menus, dialogs and internal settings. An optional light theme is outside the initial release scope.

#### Proposed base palette

| Token | Example value | Use |
|---|---|---|
| Background | `#0B0D10` | Desktop and fullscreen views |
| Surface | `#14171C` | Dock, panels and primary containers |
| Raised surface | `#1C2027` | Menus, dialogs and elevated cards |
| Border | `#2B313B` | Subtle separators and outlines |
| Primary text | `#F0F2F5` | Main readable content |
| Secondary text | `#A0A8B5` | Supporting information |
| Default accent | `#9B7CFA` | Initially proposed violet highlight |

#### Accent colour options

| Preset | Example hex |
|---|---|
| Violet (proposed default) | `#9B7CFA` |
| Electric blue | `#479BFF` |
| Cyan | `#22D3EE` |
| Emerald | `#34D399` |
| Amber | `#F5B942` |
| Crimson | `#F05263` |
| Rose | `#F472B6` |
| Silver | `#C5CBD4` |

The palette and default are proposed starting points, not finalized brand colours. Allow users to select a preset or custom accent colour in OBSIDIAN Settings, preview it immediately and persist their selection across sessions. Apply the chosen accent to selection states, active app/workspace indicators, focus rings, toggles, sliders and selected controls. Avoid tinting the entire interface or replacing the dark neutral background with the accent. Derive readable foreground, hover and pressed states from the selected accent. Keep semantic error, warning and success colours meaningful and distinguishable without colour alone.

#### Visual and implementation requirements

- Use a restrained, modern, slightly industrial visual language: dark surfaces, subtle borders, limited shadows, consistent typography and restrained motion.
- Treat accent colour as a shared semantic theme token, not a collection of hardcoded colours spread across UI components.
- Provide configurable wallpaper, font choices, spacing, animation preferences, icon sizes, top panel, dock and widget layouts.
- Use original layouts and assets, or appropriately licensed ones.
- Respect reduced-motion and accessibility preferences. Maintain readable contrast, visible keyboard focus and clear component states across every supported accent.
- Theme changes must not alter the user's Windows system-wide theme or force third-party Windows apps to adopt OBSIDIAN's colours. Native apps may still follow their own Windows or application settings.
- Keep all OBSIDIAN-owned UI visually consistent; OS-managed dialogs and third-party windows are exempt from its theme requirements.

### 5.12 Session and recovery

- Track lifecycle states: starting, active, exiting and recovery.
- Prevent accidental multiple competing instances of the shell.
- Record only application-managed transient window/taskbar changes that may require recovery.
- On normal exit, undo those changes where safe, remove custom UI surfaces and leave running Windows applications open.
- Provide a keyboard-based emergency exit and an accessible tray/menu exit if practical.
- Recover from an unexpected crash on next start. Consider a minimal watchdog if recovery requires a separate process.
- Never restore stale geometry over user changes without checking that the recorded state is still applicable.

## 6. Proposed technology stack

| Component | Preferred technology |
|---|---|
| Core engine | Rust |
| Native Windows API bindings | windows-rs (Win32, WinRT, COM) |
| Desktop UI | Qt / QML |
| Rust–Qt integration | Evaluate CXX-Qt or a small C++/Qt bridge |
| Compositing | Existing Windows DWM |
| Event processing | Windows event hooks and internal typed event dispatcher |
| User configuration | TOML or JSON |
| Local data storage | SQLite only if structured persistent data becomes necessary |
| Packaging | Native Windows executable and installer |
| Tests | Rust unit/integration tests, Windows UI and manual end-to-end tests |
| Version control | Git |

This is a recommended starting stack, not a fixed requirement. Prototype the native window integration and frontend interoperation before locking in the toolkit. A C#/.NET desktop UI (such as WPF) is a viable simpler alternative for a rapid Windows-focused MVP if Rust–Qt integration proves unnecessarily costly. Document the final choice and use one main UI runtime.

### Relevant Windows API capabilities

- User32: window enumeration, geometry, visibility and lifecycle operations.
- DWM: compositor-provided capabilities and eligible desktop thumbnails.
- Shell and activation APIs: existing shortcuts, application launching and associated-file opening.
- WinRT/COM: selected system statuses, device services and platform capabilities.
- Display and DPI APIs: monitor topology and scaling.
- Windows event notifications: track changes instead of continuously polling all windows.

Start with documented APIs such as EnumWindows, GetWindowThreadProcessId, GetWindowRect, SetWindowPos, ShowWindow and SetWinEventHook. Foreground activation is constrained by Windows rules; it must be treated as a best-effort action, not an unconditional capability.

Official starting references:

- Windows desktop window manager: https://learn.microsoft.com/windows/win32/dwm/dwm-overview
- Window positioning: https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwindowpos
- Foreground-window restrictions: https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setforegroundwindow
- Rust bindings for Windows: https://github.com/microsoft/windows-rs

## 7. Suggested repository structure

```text
obsidian/
  README.md
  docs/
    architecture.md
    decisions/
    test-plan.md
    limitations.md
  crates/
    desktop-core/
      src/
    windows-platform/
      src/
    desktop-app/
      src/
  ui/
    shell/
    components/
    overview/
    settings/
    themes/
  assets/
    icons/
    wallpapers/
  config/
    defaults.toml
  tests/
    integration/
    fixtures/
  packaging/
  scripts/
```

This structure assumes the proposed Rust and Qt architecture. If a different UI toolkit is selected, adapt the directory tree while retaining separation between platform integration, core logic and presentation. Keep third-party attribution and licensing alongside assets and dependencies.

### Internal service contracts (illustrative)

- ApplicationService: discover(), search(query), launch(appId), pin(appId).
- WindowService: listWindows(), activate(windowId), moveResize(windowId, bounds), minimize(windowId), restore(windowId), requestClose(windowId).
- WorkspaceService: list(), switchTo(id), assignWindow(windowId, workspaceId), capabilities().
- SystemService: getStatus(), setVolume(value), openSettings(section), capabilities().
- SessionService: start(), exit(), recover().
- ConfigService: load(), update(), save().

Use structured result types with explicit errors and capability flags. Do not expose raw arbitrary system commands to UI components. Treat window handles and process identities as transient; revalidate them before performing operations.

## 8. Development roadmap

### Phase 0 — Technical feasibility

Build a small disposable Windows-native prototype that proves:

1. A borderless desktop surface can coexist with Explorer.
2. Notepad and a second normal desktop application can appear above that surface.
3. Windows can be discovered, positioned, minimized and activated within documented OS restrictions.
4. An app launcher can open an existing Windows program.
5. Exit restores the original desktop experience without closing launched applications.

Test the intended Z-order, shortcuts, scaling and taskbar behavior. Record actual limitations. Select the final UI integration approach and document the decision before expanding the project.

### Phase 1 — Desktop foundation

- Create initial repository, application entry point and service boundaries.
- Implement fullscreen desktop backdrop, the dark-first theme system, accent colour presets and wallpapers.
- Add top panel with date/time and shell exit action.
- Implement lifecycle and emergency escape behavior.
- Ensure Explorer and DWM remain running throughout.

**Deliverable:** a stable, reversible alternative desktop surface.

### Phase 2 — Launcher and dock

- Implement application discovery, search, icons and favourites.
- Add application grid and launch actions.
- Build initial dock with pinned and running applications.
- Implement persistent preferences.

**Deliverable:** launch real installed applications and switch between them.

### Phase 3 — Window management

- Implement native window inventory and event synchronization.
- Add move, resize, minimize, maximize, restore and graceful close operations.
- Implement basic snapping and multiple-window switching.
- Test focus restrictions, modal dialogs, scaling and app exclusions.

**Deliverable:** usable day-to-day native Windows window management.

### Phase 4 — Activities and workspaces

- Build Activities overview with running windows and search.
- Add optional thumbnails and workspace UI.
- Implement supported workspace operations or clearly limited grouping.
- Add keyboard navigation and configurable shortcuts.

**Deliverable:** a GNOME-inspired navigation workflow.

### Phase 5 — System integration

- Add supported audio, connectivity, battery and brightness status/controls.
- Implement quick settings and safe Settings deep links or native UI fallbacks.
- Add resource monitoring and shell notifications.
- Investigate authorized system notification integration.

**Deliverable:** practical system controls with explicit capability handling.

### Phase 6 — File management and widgets

- Integrate filesystem browsing and default file handlers.
- Add a custom file manager if it provides sufficient value over Explorer.
- Implement widget framework and selected built-in widgets.
- Expand theme engine and desktop customization, including custom accent selection and live previews.

**Deliverable:** a more complete desktop environment.

### Phase 7 — Reliability, performance and distribution

- Profile idle and active resource usage.
- Test crash recovery, settings persistence and edge cases.
- Expand monitor/DPI support based on findings.
- Package the application and document installation, usage, exit and known limitations.
- Provide a clean uninstall path.

**Deliverable:** a distributable first release with honest, documented limitations.

## 9. MVP scope and acceptance tests

The minimum viable product should complete Phases 0–3 before advanced desktop features become release requirements.

| Test | Expected result |
|---|---|
| Start shell | Opens a desktop in fullscreen without replacing Explorer or requiring Linux/WSL/VM |
| Launch app | Existing Notepad/another installed program opens natively |
| Window appearance | Real application window is visible above the custom backdrop |
| Window control | Eligible window can be resized, minimized and restored |
| Application switch | Dock or launcher switches to an eligible running window; restrictions are handled gracefully |
| Search | Installed apps can be found by name |
| Persistence | Wallpaper, favourite apps, chosen accent colour and relevant settings survive restart |
| Dark theme | All OBSIDIAN-owned surfaces use the dark base palette by default |
| Accent selection | Changing a preset updates relevant controls immediately and retains readable contrast without changing the Windows system theme |
| File access | Existing local Windows files can be opened through native associations or Explorer |
| Escape | Accessible exit action and emergency shortcut return control to Windows |
| Normal exit | Custom surfaces disappear; original shell remains and open apps are not terminated |
| Failure recovery | A simulated shell failure does not permanently hide the original Windows desktop |
| Unsupported feature | A clear unavailable state or native Settings fallback appears; no fictitious success state |

The window-management proof of concept is the first technical gate. Do not spend substantial time implementing visual features before proving that real native applications can coexist with the shell.

## 10. Performance and quality requirements

- Avoid unnecessary background polling, runtime services and persistent GPU workloads.
- Keep UI animations smooth while preserving keyboard responsiveness.
- Optimize for low idle usage and fast startup.
- Keep performance measurement separate from design aspirations. Establish baseline metrics during the prototype, then set measurable CPU, RAM, GPU and startup targets.
- Recommended initial test hardware: ordinary Windows 11 x64 laptop with 16 GB RAM and integrated/discrete graphics.
- Measure cold startup, idle CPU/RAM/GPU, memory growth during prolonged use, window-event latency and overview responsiveness.
- Avoid claiming performance advantages without benchmarks.
- Use clear error reporting, accessible controls, configurable shortcuts and reduced-motion options.

## 11. Security, privacy and stability rules

- Respect existing Windows accounts, access controls, UAC and secure desktop.
- Request only the permissions necessary for each feature; normal operation must not rely on elevation.
- Never read application content, capture screenshots, collect telemetry or export user files without a clear feature requirement and appropriate user control.
- For optional thumbnails, handle sensitive or unavailable windows gracefully; do not store their contents by default.
- Use safe path handling and supported application activation. Never interpolate arbitrary search text into shell commands.
- Keep credentials out of config and logs.
- Do not disable security features, interfere with system input protections or use privileged drivers to force control of windows.
- Do not alter unrelated applications, services, startup entries or registry values.
- Keep recovery instructions accessible outside the custom shell.
- Verify third-party dependency and asset licenses before distribution.

## 12. Development instructions

1. Start with the feasibility prototype and validate actual behavior on Windows.
2. Document design decisions and known limitations in the repository.
3. Develop small, testable services with explicit responsibilities.
4. Prefer documented native APIs and capability checks over brittle OS modifications.
5. Keep presentation logic independent from Windows API calls.
6. Use real platform data for implemented features. Mark mock/demo data clearly and remove it before declaring a feature functional.
7. Restore and reconcile window state after changes; handle stale handles, race conditions and protected windows.
8. Implement error handling and fallback paths before adding broad features.
9. Exercise normal exit and crash recovery at every major milestone.
10. Prioritize the MVP over implementing all advanced controls immediately.
11. Add system integration and customization incrementally.
12. Package a standalone executable or installer with no Linux/VM runtime dependency.
13. Produce clear documentation for installation, usage, configuration, uninstall and remaining limitations.

### Definition of done

A feature is complete when its actual Windows behavior has been tested, its unsupported cases are handled, relevant tests pass and user-visible limitations are documented. A polished mock-up or successful compilation alone does not establish native integration.

## 13. Differentiation and expected outcome

Alternative desktop experiences for Windows already exist, including Cairo and Seelen UI. The project's value should come from the combination of:

- A non-intrusive, launch-and-exit workflow.
- A coherent GNOME-inspired experience with a distinctive OBSIDIAN dark-first identity and customizable accent colours.
- Low and measured resource overhead.
- Modular components and customization.
- Native Windows application and filesystem integration.
- Strong recovery and compatibility behavior.

The expected outcome is OBSIDIAN, a standalone alternative desktop environment that can be installed on a Windows machine, launched like an ordinary application, used with existing Windows software and exited safely without substituting the underlying operating system.

The main engineering uncertainty is whether the desired window-management and workspace experience can be delivered reliably using supported Windows APIs while the original shell remains active. Full workspace integration, notification aggregation, taskbar behavior and certain system controls may need to be limited or deferred as testing reveals platform constraints.

---

**One-line project description:** OBSIDIAN is a modular, dark-first native desktop environment for Windows with customizable accent colours and a GNOME-inspired workflow, preserving existing Windows applications, system functionality and the original desktop.
