# OBSIDIAN embedding probe

This standalone Windows 11 x64 prototype hosts a real Notepad or File Explorer window in a resizable OBSIDIAN client area. It uses a WinForms host and Win32 window parenting. [Windows window-parenting documentation](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setparent)

## Build and try it

Run from the repository root in standalone PowerShell with the .NET 9 SDK and Windows Desktop runtime installed.

```powershell
dotnet build .\prototype\Obsidian.Embedding\Obsidian.Embedding.csproj -c Release
& .\prototype\Obsidian.Embedding\bin\Release\net9.0-windows\Obsidian.Embedding.exe
```

1. Choose **Open test Notepad** or **Open test Explorer**. The probe creates a uniquely named temporary text file or folder for that test and watches for a new window that matches it. Explorer is opened with the Windows folder verb for a separate process.
2. Resize the probe and interact with the app in the client area. Try typing into the Notepad test document or opening **Sample folder** in Explorer.
3. Select **Detach app** or close the probe normally. The app should return to the Windows desktop with its original frame and placement. Temporary test files and folders are kept so you can inspect them afterward.

If Windows opens a test in an existing window, move the test tab to its own new window and use **Retry attachment**. The probe checks that the window was created after the launch and matches the test file or folder. It also checks that the host and target use the same DPI awareness context before making any window changes. [Windows DPI context comparison](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-aredpiawarenesscontextsequal)

Use the generated test files and folders for this experiment. Detach and normal exit run the restoration code. A crash or forced termination can interrupt restoration.

## Windows test record

The Release build passed with zero warnings and errors. A Windows smoke test exercised the same launch, attach, resize, and close paths as the probe. Notepad and a separately launched File Explorer both became native child windows. In each test the child resized from 1054 × 598 to 884 × 478 pixels, and closing the probe returned the same window to the Windows desktop. The Explorer launch required running the test outside the command sandbox after that sandbox denied its folder launch verb.

The [main OBSIDIAN workspace](../../src/Obsidian.Desktop/README.md#use-the-in-app-workspace) now uses the same hosting code. For an interactive probe check, open Notepad’s **Save As** dialog, cancel it, continue typing, then detach and verify the text is still present. In Explorer, navigate into **Sample folder**, go back, and detach. Maximized startup and mixed-DPI behavior still need a manual pass.
