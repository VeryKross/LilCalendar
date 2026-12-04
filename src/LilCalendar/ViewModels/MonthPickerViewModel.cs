using System.Globalization;
using System.Windows.Input;

namespace LilCalendar.ViewModels;

/// <summary>One day cell in the month picker.</summary>
internal sealed class MonthDayViewModel(DateOnly date, DateOnly month, DateOnly today, DateOnly selected)
{
    public DateOnly Date { get; } = date;

    public string DayNumber { get; } = date.Day.ToString(CultureInfo.CurrentCulture);

    public bool IsInMonth { get; } = date.Month == month.Month && date.Year == month.Year;

    public bool IsToday { get; } = date == today;

    public bool IsSelected { get; } = date == selected;

    public string AutomationName { get; } = date == today ? $"{DisplayFormat.LongDate(date)}, today" : DisplayFormat.LongDate(date);
}

/// <summary>The drop-down month grid used to jump to any date.</summary>
internal sealed class MonthPickerViewModel : ObservableObject
{
    private readonly Action<DateOnly> onSelected;
    private DateOnly month;
    private DateOnly today;
    private DateOnly selected;
    private IReadOnlyList<MonthDayViewModel> days = [];

    public MonthPickerViewModel(Action<DateOnly> onSelected)
    {
        this.onSelected = onSelected;
        var names = CultureInfo.CurrentCulture.DateTimeFormat.ShortestDayNames;
        var first = (int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
        DayNames = Enumerable.Range(0, 7).Select(i => names[(first + i) % 7]).ToList();
        PreviousMonthCommand = new RelayCommand(() => ShowMonth(month.AddMonths(-1)));
        NextMonthCommand = new RelayCommand(() => ShowMonth(month.AddMonths(1)));
        SelectCommand = new RelayCommand(p =>
        {
            if (p is DateOnly date)
            {
                Choose(date);
            }
        });
        GoToTodayCommand = new RelayCommand(() => Choose(today));
    }

    /// <summary>Raised after a date has been picked, so the view can close the picker.</summary>
    public event Action? Chosen;

    public IReadOnlyList<string> DayNames { get; }

    public IReadOnlyList<MonthDayViewModel> Days
    {
        get => days;
        private set => SetProperty(ref days, value);
    }

    public DateOnly Month => month;

    public string Title => DisplayFormat.MonthYear(month);

    public ICommand PreviousMonthCommand { get; }

    public ICommand NextMonthCommand { get; }

    public ICommand SelectCommand { get; }

    public ICommand GoToTodayCommand { get; }

    public void Reset(DateOnly selectedDate, DateOnly todayDate)
    {
        selected = selectedDate;
        today = todayDate;
        ShowMonth(selectedDate);
    }

    public void ShowMonth(DateOnly anyDayInMonth)
    {
        month = new DateOnly(anyDayInMonth.Year, anyDayInMonth.Month, 1);
        var first = WeekDayViewModel.StartOfWeek(month);
        Days = Enumerable.Range(0, 42).Select(i => new MonthDayViewModel(first.AddDays(i), month, today, selected)).ToList();
        OnPropertyChanged(nameof(Month));
        OnPropertyChanged(nameof(Title));
    }

    public bool Contains(DateOnly date) => Days.Count > 0 && date >= Days[0].Date && date <= Days[^1].Date;

    private void Choose(DateOnly date)
    {
        onSelected(date);
        Chosen?.Invoke();
    }
}
