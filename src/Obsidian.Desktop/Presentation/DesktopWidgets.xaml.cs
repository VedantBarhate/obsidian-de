using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Obsidian.Desktop.Core;
using Obsidian.Desktop.Windows;

namespace Obsidian.Desktop.Presentation;

public partial class DesktopWidgets : UserControl
{
    private sealed record CalendarCell(string Label, bool Header = false, bool Today = false);

    private readonly DispatcherTimer resourceTimer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
    private SystemStatus? resourceReader;
    private WidgetSettings options = WidgetSettings.Default;
    private DateTime calendarDate;

    public DesktopWidgets()
    {
        InitializeComponent();
        resourceTimer.Tick += (_, _) => ReadResources();
    }

    internal void Configure(WidgetSettings settings, bool visible)
    {
        options = settings;
        ClockCard.Visibility = settings.Clock ? Visibility.Visible : Visibility.Collapsed;
        CalendarCard.Visibility = settings.Calendar ? Visibility.Visible : Visibility.Collapsed;
        ResourceCard.Visibility = settings.Resources ? Visibility.Visible : Visibility.Collapsed;
        Visibility = visible && (settings.Clock || settings.Calendar || settings.Resources) ? Visibility.Visible : Visibility.Collapsed;
        Reconcile();
    }

    internal void UpdateDate(DateTime now)
    {
        if (!IsVisible) return;
        var culture = CultureInfo.CurrentCulture;
        if (options.Clock)
        {
            WidgetTime.Text = now.ToString("t", culture);
            WidgetDate.Text = now.ToString("D", culture);
        }

        if (options.Calendar && calendarDate != now.Date)
        {
            calendarDate = now.Date;
            ShowMonth(now.Date, culture);
        }
    }

    private void ShowMonth(DateTime today, CultureInfo culture)
    {
        var format = culture.DateTimeFormat;
        var calendar = format.Calendar;
        var first = today.AddDays(1 - calendar.GetDayOfMonth(today));
        int firstWeekday = (int)format.FirstDayOfWeek;
        int before = ((int)first.DayOfWeek - firstWeekday + 7) % 7;
        int days = calendar.GetDaysInMonth(calendar.GetYear(first), calendar.GetMonth(first), calendar.GetEra(first));
        var cells = new List<CalendarCell>();
        for (int index = 0; index < 7; index++)
            cells.Add(new(format.GetShortestDayName((DayOfWeek)((firstWeekday + index) % 7)), Header: true));
        for (int index = 0; index < before; index++) cells.Add(new(string.Empty));
        int todayNumber = calendar.GetDayOfMonth(today);
        for (int number = 1; number <= days; number++) cells.Add(new(number.ToString(culture), Today: number == todayNumber));
        CalendarMonth.Text = today.ToString("Y", culture);
        CalendarDays.ItemsSource = cells;
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => Reconcile();
    private void OnVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e) => Reconcile();
    private void OnUnloaded(object sender, RoutedEventArgs e) => StopResources();

    private void Reconcile()
    {
        if (!IsLoaded || !IsVisible)
        {
            StopResources();
            return;
        }

        UpdateDate(DateTime.Now);
        if (!options.Resources) StopResources();
        else if (resourceReader is null)
        {
            resourceReader = new SystemStatus();
            WidgetCpu.Text = "CPU · Sampling…";
            ReadMemory();
            resourceReader.ReadCpu();
            resourceTimer.Start();
        }
    }

    private void StopResources()
    {
        resourceTimer.Stop();
        resourceReader = null;
    }

    private void ReadResources()
    {
        WidgetCpu.Text = resourceReader?.ReadCpu() is { } usage ? $"CPU · {usage}%" : "CPU unavailable";
        ReadMemory();
    }

    private void ReadMemory() => WidgetMemory.Text = SystemStatus.ReadMemory() is { } memory
        ? $"Memory · {memory.Percent}%" : "Memory unavailable";
}
