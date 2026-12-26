namespace Obsidian.Desktop.Core;

internal sealed record DesktopNotification(string Title, string Message, DateTimeOffset Time)
{
    public string TimeLabel => Time.ToLocalTime().ToString("t");
}

internal sealed class DesktopNotifications
{
    private const int Capacity = 30;
    private readonly List<DesktopNotification> items = [];

    internal IReadOnlyList<DesktopNotification> Items => items;
    internal int Unread { get; private set; }
    internal event Action? Changed;

    internal void Publish(string title, string message)
    {
        var now = DateTimeOffset.Now;
        if (items.FirstOrDefault() is { } last && last.Title == title && last.Message == message &&
            now - last.Time < TimeSpan.FromSeconds(10)) return;

        items.Insert(0, new DesktopNotification(title, message, now));
        if (items.Count > Capacity) items.RemoveAt(Capacity);
        Unread = Math.Min(Unread + 1, Capacity);
        Changed?.Invoke();
    }

    internal void MarkRead()
    {
        if (Unread == 0) return;
        Unread = 0;
        Changed?.Invoke();
    }

    internal void Clear()
    {
        items.Clear();
        Unread = 0;
        Changed?.Invoke();
    }
}
