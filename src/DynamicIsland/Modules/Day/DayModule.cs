using System.Collections.ObjectModel;
using System.Collections.Specialized;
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
/// Trợ lý ngày: việc to chứa việc con, % việc to = trung bình việc con.
/// Đầu ngày (DayStart, 08:45; máy tắt thì báo khi bật): chọn việc to làm hôm nay, đặt mục tiêu %.
/// Trong ngày: kéo % việc con, ghi việc phát sinh kèm số phút, Pomodoro gắn với việc đang làm.
/// Cuối ngày (DayEnd, 18:30): so với mục tiêu, hỏi lý do chưa đạt, gợi ý mục tiêu mai theo tốc độ thật, lưu CSV.
/// Đảo chỉ hiện việc hôm nay; kế hoạch, danh sách việc và tổng kết ở cửa sổ riêng (<see cref="DayWindow"/>).
/// </summary>
public sealed partial class DayModule : IslandModule
{
    private static readonly TimeSpan RepeatEvery = TimeSpan.FromMinutes(15);
    private static readonly string FilePath = Path.Combine(SettingsStore.Folder, "day.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    // Thay đổi các thuộc tính này mới cần ghi day.json (dự báo, gợi ý... tự tính lại, không lưu).
    private static readonly HashSet<string> Persisted =
    [
        nameof(DayProject.Name), nameof(DayProject.Deadline), nameof(DayProject.ManualPercent), nameof(DayProject.Target),
        nameof(DayProject.MissReason), nameof(DayProject.CompletedOn), nameof(DayTask.Percent), nameof(Interruption.Minutes),
    ];

    private readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromSeconds(30) };
    private readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromSeconds(1) };
    private DayState _state = new();
    private DateTime _nextPeek;
    private DayMode _peekedMode;
    private DayWindow? _window;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMorning), nameof(IsEvening))]
    private DayMode _mode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlanPage), nameof(IsTasksPage), nameof(IsSummaryPage))]
    private DayPage _page = DayPage.Tasks;

    [ObservableProperty] private string _headerText = "Hôm nay";
    [ObservableProperty] private string _statsText = "";
    [ObservableProperty] private string _compactText = "";
    [ObservableProperty] private string _newProject = "";
    [ObservableProperty] private string _newInterruption = "";
    [ObservableProperty] private string _note = "";
    [ObservableProperty] private string _saveText = "Lưu tổng kết";
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private string _planText = "";
    [ObservableProperty] private string _summaryText = "";
    [ObservableProperty] private string _interruptionText = "";
    [ObservableProperty] private IReadOnlyList<DayProject> _todayProjects = [];
    [ObservableProperty] private IReadOnlyList<DayProject> _openProjects = [];
    [ObservableProperty] private IReadOnlyList<DayProject> _summaryProjects = [];

    public override string Id => "day";
    public override string Title => "Trợ lý ngày";
    public override string Glyph => "";
    public override int LivePriority => 45;
    public override double ExpandedHeight => 300;

    public ObservableCollection<DayProject> Projects { get; } = [];
    public ObservableCollection<Interruption> Interruptions { get; } = [];

    public bool IsMorning => Mode == DayMode.Morning;
    public bool IsEvening => Mode == DayMode.Evening;
    public bool IsPlanPage => Page == DayPage.Plan;
    public bool IsTasksPage => Page == DayPage.Tasks;
    public bool IsSummaryPage => Page == DayPage.Summary;
    public IReadOnlyList<int> QuickMinutes { get; } = [15, 30, 60, 120];

    private AppSettings S => Context.Settings.Current;
    private WorkFocus Focus => Context.Focus;

    protected override Task OnInitializeAsync()
    {
        Load();
        Projects.CollectionChanged += OnCollectionChanged;
        Interruptions.CollectionChanged += OnCollectionChanged;
        _save.Tick += (_, _) =>
        {
            _save.Stop();
            Save();
            Refresh();
        };
        Focus.Options = FocusOptions;
        _poll.Tick += (_, _) => Update();
        _poll.Start();
        Update();
        return Task.CompletedTask;
    }

    protected override FrameworkElement CreateExpandedView() => new DayView();

    protected override FrameworkElement CreateCompactView() => new DayCompactView();

    // ---------- Nhịp trong ngày ----------

    private void Update()
    {
        var now = DateTime.Now;
        RollOver(now.Date);

        var workday = DayPlanner.IsWorkday(now, S.DayWeekdaysOnly);
        var start = ParseTime(S.DayStart, new TimeSpan(8, 45, 0));
        var end = ParseTime(S.DayEnd, new TimeSpan(18, 30, 0));

        Mode = !workday ? DayMode.Working
            : now.TimeOfDay >= end && _state.SummarizedOn?.Date != now.Date ? DayMode.Evening
            : now.TimeOfDay >= start && now.TimeOfDay < end && _state.StartedOn?.Date != now.Date ? DayMode.Morning
            : DayMode.Working;
        IsLive = Mode != DayMode.Working;
        Refresh();

        if (Mode == DayMode.Working) return;
        if (_peekedMode != Mode) _nextPeek = now; // vừa sang đầu/cuối ngày: báo ngay
        _peekedMode = Mode;
        if (now < _nextPeek) return;
        _nextPeek = now + RepeatEvery;

        if (Mode == DayMode.Morning)
            Peek(Glyph, "Chào buổi sáng", MorningMessage(), seconds: 10, playSound: true, activate: () => ShowWindow(DayPage.Plan));
        else
            Peek(Glyph, "Tổng kết ngày", "Bấm để xem đạt mục tiêu chưa và lưu tổng kết", seconds: 10, playSound: true,
                activate: () => ShowWindow(DayPage.Summary));
    }

    private string MorningMessage()
    {
        var open = Projects.Where(p => !p.IsDone).ToList();
        if (open.Count == 0) return "Chưa có việc nào. Bấm để thêm việc và đặt kế hoạch";
        var risk = open.Where(p => p.IsAtRisk).Select(p => p.Name).ToList();
        return risk.Count > 0
            ? $"Nguy cơ trễ hạn: {string.Join(", ", risk.Take(2))}{(risk.Count > 2 ? "..." : "")}. Bấm để đặt kế hoạch"
            : $"{open.Count} Task đang làm. Bấm để chọn việc hôm nay và đặt mục tiêu";
    }

    /// <summary>Tính lại số liệu, dự báo, danh sách hiển thị và các dòng chữ.</summary>
    private void Refresh()
    {
        RefreshPomodoros(DateTime.Today);
        foreach (var p in Projects) DayPlanner.Refresh(p, _state.History, DateTime.Today, S.DayWeekdaysOnly);
        Focus.Refresh();

        var open = Projects.Where(p => !p.IsDone || p.Delta > 0 || p.IsPlanned).ToList();
        var planned = Projects.Where(p => p.IsPlanned).ToList();
        SetIfChanged(open, OpenProjects, v => OpenProjects = v);
        SetIfChanged(planned.Count > 0 ? planned : open, TodayProjects, v => TodayProjects = v);
        SetIfChanged(Projects.Where(p => p.IsPlanned || p.Delta != 0).ToList(), SummaryProjects, v => SummaryProjects = v);

        var met = planned.Count(p => p.TargetMet);
        var gained = Projects.Sum(p => Math.Max(0, p.Delta));
        var minutes = Interruptions.Sum(i => i.Minutes);
        var stats = DayReport.CollectStats(DateTime.Today);

        HeaderText = Mode switch
        {
            DayMode.Morning => "Chào buổi sáng! Đặt kế hoạch hôm nay",
            DayMode.Evening => planned.Count > 0 ? $"Tổng kết: đạt {met}/{planned.Count} mục tiêu" : "Tổng kết ngày",
            _ => planned.Count > 0 ? $"Hôm nay · đạt {met}/{planned.Count} mục tiêu" : "Hôm nay · chưa đặt kế hoạch",
        };
        CompactText = Mode == DayMode.Morning ? "Đặt kế hoạch hôm nay" : "Tổng kết ngày";
        StatsText = $"+{gained}% · {stats.Pomodoro} Pomodoro · phát sinh {FormatMinutes(minutes)} · {stats.Water} cốc nước · {stats.Sync} lần Sync";
        PlanText = planned.Count == 0
            ? "Tick Task sẽ làm hôm nay, kéo để đặt mục tiêu %."
            : $"Hôm nay làm {planned.Count} Task.";
        SummaryText = planned.Count == 0
            ? "Hôm nay chưa đặt mục tiêu. Các việc có thay đổi:"
            : $"Đạt {met}/{planned.Count} mục tiêu · tăng tổng {gained}% · phát sinh {Interruptions.Count} việc, {FormatMinutes(minutes)}";
        InterruptionText = Interruptions.Count == 0 ? "Chưa có việc phát sinh" : $"{Interruptions.Count} việc · {FormatMinutes(minutes)}";
        SaveText = _state.SummarizedOn?.Date == DateTime.Today ? "Lưu lại" : "Lưu tổng kết";
    }

    private static void SetIfChanged(List<DayProject> next, IReadOnlyList<DayProject> current, Action<IReadOnlyList<DayProject>> set)
    {
        // Chỉ thay danh sách khi đổi thành phần, để không dựng lại dòng đang kéo/sửa.
        if (!next.SequenceEqual(current)) set(next);
    }

    private void RefreshPomodoros(DateTime day)
    {
        var entries = ActivityLog.ReadSince(ActivityLog.Pomodoro, DateTime.MinValue);
        var total = entries.GroupBy(e => e.Field(0)).ToDictionary(g => g.Key, g => g.Count());
        var today = entries.Where(e => e.Time.Date == day.Date).GroupBy(e => e.Field(0)).ToDictionary(g => g.Key, g => g.Count());
        foreach (var p in Projects)
        {
            p.OwnPomodorosToday = today.GetValueOrDefault(p.Id);
            foreach (var c in p.Children)
            {
                c.PomodorosToday = today.GetValueOrDefault(c.Id);
                c.PomodorosTotal = total.GetValueOrDefault(c.Id);
            }
        }
    }

    /// <summary>
    /// Sang ngày mới: ngày cũ có thay đổi mà chưa lưu tổng kết thì tự lưu; ghi % cuối ngày vào lịch sử;
    /// bỏ việc to đã xong; lấy % hiện tại làm mốc đầu ngày; xóa mục tiêu, lý do, việc phát sinh, ghi chú.
    /// </summary>
    private void RollOver(DateTime today)
    {
        if (_state.Day.Date >= today) return;
        var previous = _state.Day.Date;
        Sync();

        var changed = Projects.Any(p => p.Delta != 0 || p.IsPlanned || p.Children.Any(c => c.Delta != 0))
            || Interruptions.Count > 0 || Note.Trim().Length > 0;
        if (changed && _state.SummarizedOn?.Date != previous)
        {
            RefreshPomodoros(previous);
            DayReport.Write(S, previous, _state, automatic: true);
        }
        if (Projects.Count > 0) DayPlanner.Record(_state, previous);

        foreach (var done in Projects.Where(p => p.IsDone).ToList()) Projects.Remove(done);
        foreach (var p in Projects)
        {
            p.StartPercent = p.Percent;
            p.Target = null;
            p.MissReason = null;
            foreach (var c in p.Children) c.StartPercent = c.Percent;
        }
        Interruptions.Clear();
        _state.Day = today;
        Note = "";
        Message = "";
        Save();
    }

    // ---------- Lệnh ----------

    [RelayCommand]
    private void ShowWindow(object? page)
    {
        Page = page switch
        {
            DayPage p => p,
            string s when Enum.TryParse<DayPage>(s, out var p) => p,
            _ => Mode switch { DayMode.Morning => DayPage.Plan, DayMode.Evening => DayPage.Summary, _ => Page },
        };
        if (_window is null)
        {
            _window = new DayWindow { DataContext = this };
            _window.Closed += (_, _) =>
            {
                _window = null;
                Sync();
                Save();
            };
            _window.Show();
        }
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    [RelayCommand]
    private void ShowPage(string? page)
    {
        if (Enum.TryParse<DayPage>(page, out var p)) Page = p;
    }

    [RelayCommand]
    private void StartDay()
    {
        _state.StartedOn = DateTime.Today;
        Save();
        Update();
        Page = DayPage.Tasks;
    }

    [RelayCommand]
    private void SaveSummary()
    {
        Sync();
        RefreshPomodoros(DateTime.Today);
        if (DayReport.Write(S, DateTime.Today, _state, automatic: false))
        {
            DayPlanner.Record(_state, DateTime.Today);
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
    private void AddProject()
    {
        var name = NewProject.Trim();
        if (name.Length == 0) return;
        var project = new DayProject { Name = name };
        // Thêm trong giờ làm, sau khi đã đặt kế hoạch: coi như làm luôn hôm nay.
        if (_state.StartedOn?.Date == DateTime.Today) project.IsPlanned = true;
        Projects.Add(project);
        NewProject = "";
    }

    [RelayCommand]
    private void RemoveProject(DayProject? project)
    {
        if (project is not null) Projects.Remove(project);
    }

    [RelayCommand]
    private void AddChild(DayProject? project)
    {
        if (project is null) return;
        var name = project.NewChildName.Trim();
        if (name.Length == 0) return;
        project.Children.Add(new DayTask { Name = name });
        project.NewChildName = "";
    }

    [RelayCommand]
    private void RemoveChild(DayTask? task)
    {
        if (task is null) return;
        Projects.FirstOrDefault(p => p.Children.Contains(task))?.Children.Remove(task);
    }

    /// <summary>Thêm việc phát sinh với số phút bấm chọn (15, 30, 60...). Chưa gõ tên thì đặt tên chung.</summary>
    [RelayCommand]
    private void AddInterruption(object? minutes)
    {
        var m = minutes switch { int i => i, string s when int.TryParse(s, out var i) => i, _ => 15 };
        var name = NewInterruption.Trim();
        Interruptions.Add(new Interruption { Name = name.Length > 0 ? name : $"Phát sinh lúc {DateTime.Now:HH:mm}", Minutes = m });
        NewInterruption = "";
        Message = $"Đã ghi phát sinh {FormatMinutes(m)}";
    }

    [RelayCommand]
    private void RemoveInterruption(Interruption? item)
    {
        if (item is not null) Interruptions.Remove(item);
    }

    /// <summary>Chọn việc cho Pomodoro và bắt đầu luôn một vòng tập trung.</summary>
    [RelayCommand]
    private void FocusOn(object? target)
    {
        var option = target switch
        {
            DayTask t when Projects.FirstOrDefault(p => p.Children.Contains(t)) is { } p => new FocusOption(t.Id, $"{p.Name} · {t.Name}"),
            DayProject p => new FocusOption(p.Id, p.Name),
            _ => null,
        };
        if (option is null) return;
        Focus.Current = option;
        Focus.StartPomodoro?.Invoke();
        Message = Focus.StartPomodoro is null ? $"Đang làm: {option.Name}" : $"Pomodoro cho: {option.Name}";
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

    /// <summary>Việc cho Pomodoro chọn: việc con chưa xong của việc to hôm nay trước, rồi các việc khác.</summary>
    private IReadOnlyList<FocusOption> FocusOptions() =>
        Projects.Where(p => !p.IsDone)
            .OrderByDescending(p => p.IsPlanned)
            .SelectMany(p => p.HasChildren
                ? p.Children.Where(c => !c.IsDone).Select(c => new FocusOption(c.Id, $"{p.Name} · {c.Name}"))
                : [new FocusOption(p.Id, p.Name)])
            .ToList();

    // ---------- Kéo thả sắp xếp ----------

    /// <summary>Kéo được Task lên Task khác, hoặc việc con lên việc con cùng Task.</summary>
    public bool CanMove(object item, object target) => !ReferenceEquals(item, target) && (item, target) switch
    {
        (DayProject, DayProject) => true,
        (DayTask a, DayTask b) => OwnerOf(a) is { } owner && owner.Children.Contains(b),
        _ => false,
    };

    /// <summary>Đặt <paramref name="item"/> ngay trước (hoặc sau) <paramref name="target"/>. Thứ tự được lưu lại.</summary>
    public void Move(object item, object target, bool after)
    {
        if (!CanMove(item, target)) return;
        switch (item)
        {
            case DayProject p: MoveIn(Projects, p, (DayProject)target, after); break;
            case DayTask t when OwnerOf(t) is { } owner: MoveIn(owner.Children, t, (DayTask)target, after); break;
        }
        QueueSave();
    }

    private DayProject? OwnerOf(DayTask task) => Projects.FirstOrDefault(p => p.Children.Contains(task));

    private static void MoveIn<T>(ObservableCollection<T> list, T item, T target, bool after)
    {
        var from = list.IndexOf(item);
        var to = list.IndexOf(target) + (after ? 1 : 0);
        if (from < to) to--;
        if (from < 0 || to < 0 || from == to) return;
        list.Move(from, Math.Min(to, list.Count - 1));
    }

    // ---------- Theo dõi thay đổi, lưu ----------

    partial void OnNoteChanged(string value) => QueueSave();

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // Kéo đổi chỗ (Move) không thêm phần tử mới: không gắn theo dõi lần nữa.
        if (e.Action != NotifyCollectionChangedAction.Move)
            foreach (var item in e.NewItems ?? Array.Empty<object>()) Watch(item);
        QueueSave();
    }

    private void Watch(object item)
    {
        switch (item)
        {
            case DayProject p:
                p.Attach();
                p.PropertyChanged += OnItemChanged;
                p.Children.CollectionChanged += OnCollectionChanged;
                foreach (var c in p.Children) Watch(c);
                break;
            case INotifyPropertyChanged n:
                n.PropertyChanged += OnItemChanged;
                break;
        }
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is { } name && Persisted.Contains(name)) QueueSave();
    }

    private void QueueSave()
    {
        _save.Stop();
        _save.Start();
    }

    /// <summary>Chép danh sách đang hiện vào dữ liệu lưu.</summary>
    private void Sync()
    {
        _state.Projects = Projects.ToList();
        _state.Interruptions = Interruptions.ToList();
        _state.Note = Note;
    }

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

        var before = _state.Projects.Count;
        DayMigration.Run(_state);
        foreach (var p in _state.Projects)
        {
            Watch(p);
            Projects.Add(p);
        }
        foreach (var i in _state.Interruptions)
        {
            Watch(i);
            Interruptions.Add(i);
        }
        Note = _state.Note;
        if (_state.Projects.Count != before) Log.Info($"Trợ lý ngày: chuyển {_state.Projects.Count - before} việc to từ dữ liệu cũ");
        Save();
    }

    private void Save()
    {
        Sync();
        try
        {
            Directory.CreateDirectory(SettingsStore.Folder);
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(_state, JsonOptions));
            File.Move(temp, FilePath, overwrite: true);
        }
        catch (Exception ex) { Log.Error("Không ghi được day.json", ex); }
    }

    private static TimeSpan ParseTime(string? text, TimeSpan fallback) =>
        TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out var t) ? t : fallback;

    private static string FormatMinutes(int minutes) =>
        minutes >= 60 ? $"{minutes / 60} giờ{(minutes % 60 > 0 ? $" {minutes % 60} phút" : "")}" : $"{minutes} phút";

    public override void Dispose()
    {
        if (_save.IsEnabled) Save();
        _save.Stop();
        _poll.Stop();
        _window?.Close();
    }
}
