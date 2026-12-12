using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DynamicIsland.Core;

namespace DynamicIsland.Modules.Day;

/// <summary>
/// Trợ lý ngày: theo dõi đầu việc với % tự nhập.
/// Đầu ngày (DayStart, mặc định 08:45; máy tắt lúc đó thì báo ngay khi bật) báo các việc đang làm cần tiếp tục.
/// Cuối ngày (DayEnd, mặc định 18:30) nhắc cập nhật % và lưu tổng kết ra CSV, kèm số Pomodoro, cốc nước, lần Sync.
/// Việc chưa 100% tự chuyển sang hôm sau; quên lưu thì sang ngày mới tự lưu thay.
/// </summary>
public sealed partial class DayModule : IslandModule
{
    private static readonly TimeSpan RepeatEvery = TimeSpan.FromMinutes(15);
    private static readonly string FilePath = Path.Combine(SettingsStore.Folder, "day.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromSeconds(30) };
    private readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromSeconds(1) };
    private DayState _state = new();
    private DateTime _nextPeek;
    private DayMode _peekedMode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMorning), nameof(IsEvening))]
    private DayMode _mode;

    [ObservableProperty] private string _headerText = "Hôm nay";
    [ObservableProperty] private string _statsText = "";
    [ObservableProperty] private string _compactText = "";
    [ObservableProperty] private string _newTask = "";
    [ObservableProperty] private string _note = "";
    [ObservableProperty] private string _saveText = "Lưu tổng kết";
    [ObservableProperty] private string _message = "";

    public override string Id => "day";
    public override string Title => "Trợ lý ngày";
    public override string Glyph => "\uE787";
    public override int LivePriority => 45;
    public override double ExpandedHeight => 300;

    public ObservableCollection<DayTask> Tasks { get; } = [];

    public bool IsMorning => Mode == DayMode.Morning;
    public bool IsEvening => Mode == DayMode.Evening;

    private AppSettings S => Context.Settings.Current;

    protected override Task OnInitializeAsync()
    {
        Load();
        _save.Tick += (_, _) =>
        {
            _save.Stop();
            Save();
        };
        _poll.Tick += (_, _) => Update();
        _poll.Start();
        Update();
        return Task.CompletedTask;
    }

    protected override FrameworkElement CreateExpandedView() => new DayView();

    protected override FrameworkElement CreateCompactView() => new DayCompactView();

    private void Update()
    {
        var now = DateTime.Now;
        RollOver(now.Date);

        var workday = !S.DayWeekdaysOnly || now.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
        var start = ParseTime(S.DayStart, new TimeSpan(8, 45, 0));
        var end = ParseTime(S.DayEnd, new TimeSpan(18, 30, 0));

        Mode = !workday ? DayMode.Working
            : now.TimeOfDay >= end && _state.SummarizedOn?.Date != now.Date ? DayMode.Evening
            : now.TimeOfDay >= start && now.TimeOfDay < end && _state.StartedOn?.Date != now.Date ? DayMode.Morning
            : DayMode.Working;
        IsLive = Mode != DayMode.Working;
        RefreshTexts();

        if (Mode == DayMode.Working) return;
        if (_peekedMode != Mode) _nextPeek = now; // vừa chuyển sang đầu/cuối ngày: báo ngay
        _peekedMode = Mode;
        if (now < _nextPeek) return;
        _nextPeek = now + RepeatEvery;

        if (Mode == DayMode.Morning)
            Peek(Glyph, "Chào buổi sáng", MorningMessage(), seconds: 10, playSound: true);
        else
            Peek(Glyph, "Tổng kết ngày", "Hôm nay làm được gì? Cập nhật % rồi bấm Lưu tổng kết", seconds: 10, playSound: true);
    }

    private string MorningMessage()
    {
        var open = Tasks.Where(t => !t.IsDone).OrderByDescending(t => t.Percent).ToList();
        if (open.Count == 0) return "Chưa có việc nào, bấm vào đảo để thêm việc hôm nay";
        var top = string.Join(" · ", open.Take(2).Select(t => $"{t.Name} {t.Percent}%"));
        return open.Count > 2 ? $"Tiếp tục {open.Count} việc: {top}..." : $"Tiếp tục: {top}";
    }

    private void RefreshTexts()
    {
        var open = Tasks.Count(t => !t.IsDone);
        var gained = Tasks.Sum(t => Math.Max(0, t.Delta));
        HeaderText = Mode switch
        {
            DayMode.Morning => open == 0 ? "Chào buổi sáng! Thêm việc hôm nay" : $"Chào buổi sáng! {open} việc cần tiếp tục",
            DayMode.Evening => "Tổng kết ngày: cập nhật % từng việc",
            _ => open == 0 ? "Hôm nay" : $"Hôm nay · {open} việc đang làm",
        };
        CompactText = Mode == DayMode.Morning ? (open == 0 ? "Việc hôm nay" : $"{open} việc tiếp tục") : "Tổng kết ngày";

        var stats = DayReport.CollectStats(DateTime.Today);
        StatsText = $"Tiến độ +{gained}% · {stats.Pomodoro} Pomodoro · {stats.Water} cốc nước · {stats.Sync} lần Sync";
        SaveText = _state.SummarizedOn?.Date == DateTime.Today ? "Lưu lại" : "Lưu tổng kết";
    }

    /// <summary>
    /// Sang ngày mới: ngày cũ có thay đổi mà chưa lưu tổng kết thì tự lưu; bỏ việc đã xong;
    /// lấy % hiện tại làm mốc đầu ngày mới.
    /// </summary>
    private void RollOver(DateTime today)
    {
        if (_state.Day.Date >= today) return;

        var previous = _state.Day.Date;
        var changed = Tasks.Any(t => t.Delta != 0 || t.Created.Date == previous) || Note.Trim().Length > 0;
        if (changed && _state.SummarizedOn?.Date != previous)
            DayReport.Write(S, previous, Tasks.ToList(), Note, automatic: true);

        foreach (var done in Tasks.Where(t => t.IsDone).ToList()) Tasks.Remove(done);
        foreach (var task in Tasks) task.StartPercent = task.Percent;
        _state.Day = today;
        Note = "";
        Message = "";
        Save();
    }

    [RelayCommand]
    private void StartDay()
    {
        _state.StartedOn = DateTime.Today;
        Save();
        Update();
    }

    [RelayCommand]
    private void SaveSummary()
    {
        if (DayReport.Write(S, DateTime.Today, Tasks.ToList(), Note, automatic: false))
        {
            _state.SummarizedOn = DateTime.Today;
            _state.StartedOn ??= DateTime.Today;
            Message = $"Đã lưu lúc {DateTime.Now:HH:mm}";
            Save();
        }
        else
        {
            Message = "Không lưu được: đóng file tổng kết trong Excel rồi thử lại";
        }
        Update();
    }

    [RelayCommand]
    private void AddTask()
    {
        var name = NewTask.Trim();
        if (name.Length == 0) return;
        Track(new DayTask { Name = name });
        NewTask = "";
        QueueSave();
    }

    [RelayCommand]
    private void RemoveTask(DayTask? task)
    {
        if (task is null) return;
        Tasks.Remove(task);
        QueueSave();
    }

    [RelayCommand]
    private void OpenReports()
    {
        try
        {
            var folder = DayReport.Folder(S);
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) { Log.Error("Không mở được thư mục tổng kết", ex); }
    }

    partial void OnNoteChanged(string value) => QueueSave();

    private void Track(DayTask task)
    {
        task.PropertyChanged += OnTaskChanged;
        Tasks.Add(task);
    }

    private void OnTaskChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DayTask.Name) or nameof(DayTask.Percent)) QueueSave();
    }

    private void QueueSave()
    {
        _save.Stop();
        _save.Start();
        if (Context is not null) RefreshTexts();
    }

    private static TimeSpan ParseTime(string? text, TimeSpan fallback) =>
        TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out var t) ? t : fallback;

    private void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                _state = JsonSerializer.Deserialize<DayState>(File.ReadAllText(FilePath), JsonOptions) ?? new();
        }
        catch (Exception ex)
        {
            Log.Error("Đọc day.json lỗi", ex);
            try { File.Copy(FilePath, FilePath + ".broken", overwrite: true); } catch { }
        }
        foreach (var task in _state.Tasks) Track(task);
        Note = _state.Note;
    }

    private void Save()
    {
        _state.Tasks = Tasks.ToList();
        _state.Note = Note;
        try
        {
            Directory.CreateDirectory(SettingsStore.Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(_state, JsonOptions));
        }
        catch (Exception ex) { Log.Error("Không ghi được day.json", ex); }
    }

    public override void Dispose()
    {
        if (_save.IsEnabled) Save();
        _save.Stop();
        _poll.Stop();
    }
}
