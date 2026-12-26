using System.ComponentModel;
using Obsidian.WindowHosting;

namespace Obsidian.Embedding;

internal sealed partial class ProbeWindow : Form
{
    private sealed record TestRequest(string Name, EmbeddedAppLaunch Launch);

    private static readonly Color Surface = Color.FromArgb(20, 23, 28);
    private static readonly Color Background = Color.FromArgb(11, 13, 16);
    private static readonly Color TextColor = Color.FromArgb(240, 242, 245);
    private readonly HostPanel viewport = new() { Dock = DockStyle.Fill, BackColor = Background, AccessibleName = "Embedded application area" };
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 150 };
    private readonly Label status = new() { AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(12, 8, 12, 8) };
    private readonly Button detach;
    private readonly Button retry;
    private TestRequest? pending;
    private EmbeddedWindow? lease;
    private string? attachedName;
    private long deadline;

    internal ProbeWindow()
    {
        Text = "OBSIDIAN Embedding Probe";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1060, 700);
        MinimumSize = new Size(640, 380);
        Font = new Font("Segoe UI", 10);
        BackColor = Surface;
        ForeColor = TextColor;

        var panel = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(8, 4, 8, 4), WrapContents = false };
        panel.Controls.Add(MakeButton("Open test Notepad", () => Launch(explorer: false)));
        panel.Controls.Add(MakeButton("Open test Explorer", () => Launch(explorer: true)));
        retry = MakeButton("Retry attachment", Retry);
        detach = MakeButton("Detach app", () => ReleaseWindow());
        panel.Controls.Add(retry);
        panel.Controls.Add(detach);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(panel, 0, 0);
        layout.Controls.Add(viewport, 0, 1);
        layout.Controls.Add(status, 0, 2);
        Controls.Add(layout);

        viewport.SizeChanged += (_, _) => FitWindow();
        timer.Tick += (_, _) => CheckWindows();
        timer.Start();
        SetStatus("Open a dedicated test window to try embedding it here.");
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (!e.Cancel && !ReleaseWindow()) e.Cancel = true;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        timer.Dispose();
        base.OnFormClosed(e);
    }

    private static Button MakeButton(string text, Action click)
    {
        var button = new Button
        {
            Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10, 5, 10, 5), FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(28, 32, 39), ForeColor = TextColor, UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderColor = Color.FromArgb(67, 75, 89);
        button.Click += (_, _) => click();
        return button;
    }

    private void Launch(bool explorer)
    {
        if (!ReleaseWindow()) return;
        pending = null;
        deadline = 0;

        try
        {
            string name = explorer ? "File Explorer" : "Notepad";
            pending = new TestRequest(name, EmbeddedAppLaunch.Start(explorer ? EmbeddableApp.FileExplorer : EmbeddableApp.Notepad, sample: true));
            Retry();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception)
        {
            SetStatus($"The test could not start. {error.Message}");
        }
    }

    private void Retry()
    {
        if (pending is not { } request) return;
        deadline = Environment.TickCount64 + 12_000;
        SetStatus($"Waiting for a new {request.Name} window for {request.Launch.Marker}…");
    }

    private void CheckWindows()
    {
        if (lease is { IsAlive: false })
        {
            lease = null;
            attachedName = null;
            SetStatus("The test app closed its own window.");
        }
        else if (lease is { IsAttached: false })
        {
            return;
        }

        if (pending is not { } request || deadline == 0) return;
        if (request.Launch.FindWindow() is { } match)
        {
            pending = null;
            deadline = 0;
            TryAttach(request.Name, match);
        }
        else if (Environment.TickCount64 >= deadline)
        {
            deadline = 0;
            SetStatus($"No new standalone {request.Name} window appeared for {request.Launch.Marker}. Move its test tab to a new window, then retry.");
        }
    }

    private void TryAttach(string app, WindowIdentity target)
    {
        try
        {
            lease = new EmbeddedWindow(target, viewport.Handle);
            attachedName = app;
            lease.Attach();
            Activate();
            ReportAttachment();
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException)
        {
            if (ReleaseWindow()) SetStatus($"Could not embed {app}. {error.Message}");
        }
    }

    private void FitWindow()
    {
        if (lease is not { IsAttached: true }) return;
        try
        {
            lease.Fit();
            ReportAttachment();
        }
        catch (Win32Exception error)
        {
            SetStatus($"The attached window did not resize. {error.Message}");
        }
    }

    private void ReportAttachment()
    {
        SetStatus($"Embedded {attachedName} in the {viewport.ClientSize.Width} × {viewport.ClientSize.Height} host. Detach returns it to Windows.");
    }

    private bool ReleaseWindow()
    {
        if (lease is null) return true;
        try
        {
            lease.Restore();
            SetStatus($"{attachedName} returned to the Windows desktop.");
            lease = null;
            attachedName = null;
            UpdateButtons();
            return true;
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException)
        {
            SetStatus($"The app could not be detached. {error.Message} Try Detach app again before exiting.");
            return false;
        }
    }

    private void SetStatus(string message)
    {
        status.Text = message;
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        detach.Enabled = lease is not null;
        retry.Enabled = pending is not null && deadline == 0;
    }

    private sealed class HostPanel : Panel
    {
        protected override CreateParams CreateParams
        {
            get
            {
                const int clipChildren = 0x02000000;
                var parameters = base.CreateParams;
                parameters.Style |= clipChildren;
                return parameters;
            }
        }
    }
}
