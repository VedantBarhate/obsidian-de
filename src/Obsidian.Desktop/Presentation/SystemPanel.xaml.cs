using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Obsidian.Desktop.Core;
using Obsidian.Desktop.Windows;

namespace Obsidian.Desktop.Presentation;

public partial class SystemPanel : UserControl
{
    private readonly DesktopNotifications notifications;
    private readonly SystemStatus system = new();
    private readonly DispatcherTimer refreshTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer volumeTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(180) };
    private AudioOutputState? audio;
    private (string DeviceId, int Volume)? pendingVolume;
    private int audioVersion;
    private bool reading;
    private bool writingAudio;
    private bool updatingVolume;
    private bool sampledCpu;

    internal event Action? Finished;

    internal SystemPanel(DesktopNotifications notifications)
    {
        this.notifications = notifications;
        InitializeComponent();
        refreshTimer.Tick += OnRefresh;
        volumeTimer.Tick += OnApplyVolume;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        notifications.Changed += UpdateNotifications;
        ShowNotifications(false);
        QuickSettingsButton.Focus();
        await RefreshAsync();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        refreshTimer.Stop();
        volumeTimer.Stop();
        pendingVolume = null;
        notifications.Changed -= UpdateNotifications;
    }

    private async void OnQuickSettings(object sender, RoutedEventArgs e)
    {
        ShowNotifications(false);
        await RefreshAsync();
    }
    private void OnNotifications(object sender, RoutedEventArgs e) => ShowNotifications(true);

    private void ShowNotifications(bool show)
    {
        NotificationView.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        QuickSettings.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        SetActiveTab(NotificationsButton, show);
        SetActiveTab(QuickSettingsButton, !show);

        if (show)
        {
            refreshTimer.Stop();
            ShowLockConfirmation(false);
            notifications.MarkRead();
        }
        else refreshTimer.Start();

        UpdateNotifications();
    }

    private static void SetActiveTab(Button button, bool active)
    {
        button.SetResourceReference(BorderBrushProperty, active ? "AccentBrush" : "BorderBrush");
        AutomationProperties.SetItemStatus(button, active ? "Selected" : string.Empty);
    }

    private void UpdateNotifications()
    {
        if (NotificationView.IsVisible && notifications.Unread > 0)
        {
            notifications.MarkRead();
            return;
        }

        int unread = notifications.Unread;
        NotificationsButton.Content = unread > 0 ? $"_Notifications ({unread})" : "_Notifications";
        NotificationList.ItemsSource = notifications.Items.ToArray();
        bool hasHistory = notifications.Items.Count > 0;
        EmptyNotifications.Visibility = hasHistory ? Visibility.Collapsed : Visibility.Visible;
        ClearButton.IsEnabled = hasHistory;
    }

    private void OnClear(object sender, RoutedEventArgs e)
    {
        notifications.Clear();
        NotificationsButton.Focus();
    }

    private async void OnRefresh(object? sender, EventArgs e) => await RefreshAsync();

    private async Task RefreshAsync()
    {
        if (reading || !QuickSettings.IsVisible || Window.GetWindow(this)?.WindowState == WindowState.Minimized) return;
        reading = true;
        int version = audioVersion;
        bool readAudio = pendingVolume is null && !writingAudio;
        try
        {
            var values = await Task.Run(() => (Power: SystemStatus.ReadPower(), Network: SystemStatus.ReadConnectivity(),
                Cpu: system.ReadCpu(), Memory: SystemStatus.ReadMemory(), Audio: readAudio ? AudioOutput.Read() : null));
            if (!QuickSettings.IsVisible) return;

            PowerValue.Text = FormatPower(values.Power);
            NetworkValue.Text = values.Network switch
            {
                Connectivity.Internet => "Internet access",
                Connectivity.LocalNetwork => "Local network only",
                Connectivity.Disconnected => "No network connection",
                _ => "Network status unavailable"
            };
            ShowResources(values.Cpu, values.Memory);
            if (version == audioVersion && values.Audio is { } output && pendingVolume is null && !writingAudio)
                ShowAudio(output);
        }
        finally { reading = false; }
    }

    private static string FormatPower(PowerReading power)
    {
        if (power.HasBattery is null) return "Battery status unavailable";
        if (power.HasBattery == false) return "No battery detected";

        string charge = power.Charge is { } percent ? $"{percent}%" : "Battery level unavailable";
        string? source = power.Charging ? "Charging" : power.PluggedIn switch
        {
            true => "Plugged in",
            false => "On battery",
            _ => null
        };
        return string.Join(" · ", new[] { charge, source, power.Saver ? "Energy saver on" : null }.OfType<string>());
    }

    private void ShowResources(int? cpu, MemoryReading? memory)
    {
        CpuValue.Text = cpu is { } usage ? $"CPU · {usage}%" : sampledCpu ? "CPU unavailable" : "CPU · Sampling…";
        CpuBar.Visibility = cpu is null ? Visibility.Hidden : Visibility.Visible;
        CpuBar.Value = cpu ?? 0;
        sampledCpu = true;

        const double bytesInGiB = 1024d * 1024 * 1024;
        MemoryValue.Text = memory is { } ram
            ? $"Memory · {ram.UsedBytes / bytesInGiB:0.0} of {ram.TotalBytes / bytesInGiB:0.0} GiB ({ram.Percent}%)"
            : "Memory usage unavailable";
        MemoryBar.Visibility = memory is null ? Visibility.Hidden : Visibility.Visible;
        MemoryBar.Value = memory?.Percent ?? 0;
    }

    private void ShowAudio(AudioOutputResult output)
    {
        audio = output.State;
        AudioControls.Visibility = audio is null ? Visibility.Collapsed : Visibility.Visible;
        if (audio is { } state)
        {
            AudioStatus.Text = state.Muted ? $"Default output · Muted ({state.Volume}%)" : $"Default output · {state.Volume}%";
            MuteButton.Content = state.Muted ? "Un_mute" : "_Mute";
            if (pendingVolume is null)
            {
                updatingVolume = true;
                Volume.Value = state.Volume;
                updatingVolume = false;
            }
        }
        else AudioStatus.Text = output.Message ?? "Audio status unavailable.";

        UpdateAudioControls();
    }

    private void UpdateAudioControls()
    {
        Volume.IsEnabled = audio is not null;
        MuteButton.IsEnabled = Volume.IsEnabled && pendingVolume is null;
    }

    private void OnVolumeChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (updatingVolume || audio is not { } current || !IsLoaded) return;
        pendingVolume = (current.DeviceId, (int)e.NewValue);
        UpdateAudioControls();
        volumeTimer.Stop();
        volumeTimer.Start();
    }

    private async void OnApplyVolume(object? sender, EventArgs e)
    {
        if (writingAudio || Volume.IsMouseCaptureWithin) return;
        volumeTimer.Stop();
        if (pendingVolume is not { } requested) return;
        pendingVolume = null;
        await ChangeAudioAsync(() => AudioOutput.SetVolume(requested.DeviceId, requested.Volume));
    }

    private async void OnMute(object sender, RoutedEventArgs e)
    {
        if (audio is not { } state || writingAudio || pendingVolume is not null) return;
        await ChangeAudioAsync(() => AudioOutput.SetMute(state.DeviceId, !state.Muted));
    }

    private async Task ChangeAudioAsync(Func<AudioOutputResult> request)
    {
        writingAudio = true;
        audioVersion++;
        try
        {
            var result = await Task.Run(request);
            if (IsLoaded) ShowAudio(result);
            Report("Audio output", result.Message);
        }
        finally { writingAudio = false; }
    }

    private void OnSettings(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string uri }) OpenSystemTarget(uri, "Windows Settings");
    }

    private void OnTaskManager(object sender, RoutedEventArgs e) =>
        OpenSystemTarget(Path.Combine(Environment.SystemDirectory, "Taskmgr.exe"), "Task Manager");

    private void OpenSystemTarget(string target, string name)
    {
        try
        {
            AppCatalog.OpenWithShell(target);
            Report(name, null);
        }
        catch (Exception error) when (error is Win32Exception or UnauthorizedAccessException)
        {
            Report(name, $"Could not open {name}. {error.Message}");
        }
    }

    private void Report(string title, string? message)
    {
        ActionStatus.Text = message;
        ActionStatus.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
        if (message is not null) notifications.Publish(title, message);
    }

    private void OnLock(object sender, RoutedEventArgs e)
    {
        ShowLockConfirmation(true);
        LockConfirmation.BringIntoView();
        CancelLockButton.Focus();
    }

    private void OnCancelLock(object sender, RoutedEventArgs e) => CancelLock();

    private void CancelLock()
    {
        ShowLockConfirmation(false);
        LockButton.Focus();
    }

    private void ShowLockConfirmation(bool show) => LockConfirmation.Visibility = show ? Visibility.Visible : Visibility.Collapsed;

    private void OnConfirmLock(object sender, RoutedEventArgs e)
    {
        if (!LockConfirmation.IsVisible) return;
        ShowLockConfirmation(false);
        if (SystemStatus.LockSession() is { } error) Report("Lock Windows", error);
        else Finished?.Invoke();
    }

    private void OnDone(object sender, RoutedEventArgs e) => Finished?.Invoke();

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        if (LockConfirmation.IsVisible) CancelLock();
        else Finished?.Invoke();
    }
}
