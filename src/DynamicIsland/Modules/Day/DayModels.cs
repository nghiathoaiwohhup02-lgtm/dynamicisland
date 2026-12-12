using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace DynamicIsland.Modules.Day;

internal static class Ids
{
    public static string New() => Guid.NewGuid().ToString("N")[..10];
}

/// <summary>Việc con: tên và % tự kéo. StartPercent là % lúc đầu ngày, để tính hôm nay làm thêm bao nhiêu.</summary>
public sealed partial class DayTask : ObservableObject
{
    public string Id { get; set; } = Ids.New();

    [ObservableProperty] private string _name = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Delta), nameof(DeltaText), nameof(IsDone))]
    private int _percent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Delta), nameof(DeltaText))]
    private int _startPercent;

    public DateTime Created { get; set; } = DateTime.Now;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PomodoroText))]
    [property: JsonIgnore]
    private int _pomodorosToday;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PomodoroText))]
    [property: JsonIgnore]
    private int _pomodorosTotal;

    [JsonIgnore] public int Delta => Percent - StartPercent;
    [JsonIgnore] public string DeltaText => Delta switch { > 0 => $"+{Delta}", < 0 => $"{Delta}", _ => "" };
    [JsonIgnore] public bool IsDone => Percent >= 100;
    [JsonIgnore] public string PomodoroText => PomodorosTotal == 0 ? "" : $"{PomodorosToday}/{PomodorosTotal} vòng";
}

/// <summary>Một lý do chọn nhanh khi việc to chưa đạt mục tiêu.</summary>
public sealed partial class ReasonOption(DayProject owner, string text) : ObservableObject
{
    public string Text { get; } = text;
    public bool IsSelected
    {
        get => owner.MissReason == Text;
        set => owner.MissReason = value ? Text : owner.MissReason == Text ? null : owner.MissReason;
    }
    internal void Notify() => OnPropertyChanged(nameof(IsSelected));
}

/// <summary>
/// Việc to (hạng mục) chứa các việc con. % = trung bình % việc con; chưa có việc con thì tự kéo.
/// Mục tiêu đặt mỗi sáng (Target = null là hôm nay không làm), hạn chót để dự báo trễ.
/// </summary>
public sealed partial class DayProject : ObservableObject
{
    public static readonly string[] Reasons = ["Bị chen việc", "Chờ người khác", "Ước sai", "Khác"];

    public DayProject() => ReasonOptions = Reasons.Select(r => new ReasonOption(this, r)).ToList();

    public string Id { get; set; } = Ids.New();

    [ObservableProperty] private string _name = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DeadlineText))]
    private DateTime? _deadline;

    /// <summary>% tự kéo khi chưa có việc con.</summary>
    [ObservableProperty] private int _manualPercent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Delta), nameof(DeltaText))]
    private int _startPercent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlanned), nameof(TargetValue), nameof(TargetMet), nameof(TargetText))]
    private int? _target;

    [ObservableProperty] private string? _missReason;

    public DateTime Created { get; set; } = DateTime.Now;

    public ObservableCollection<DayTask> Children { get; set; } = [];

    // Do trợ lý tính lại mỗi lần làm mới, không lưu.
    [ObservableProperty][property: JsonIgnore] private string _forecastText = "";
    [ObservableProperty][property: JsonIgnore] private bool _isAtRisk;
    [ObservableProperty][property: JsonIgnore] private int? _suggestedTarget;
    [ObservableProperty][property: JsonIgnore] private string _suggestionText = "";
    [ObservableProperty][property: JsonIgnore] private string _newChildName = "";

    [JsonIgnore] public IReadOnlyList<ReasonOption> ReasonOptions { get; }

    [JsonIgnore] public bool HasChildren => Children.Count > 0;

    [JsonIgnore]
    public int Percent => Children.Count > 0 ? (int)Math.Round(Children.Average(c => c.Percent)) : ManualPercent;

    [JsonIgnore] public int Delta => Percent - StartPercent;
    [JsonIgnore] public string DeltaText => Delta switch { > 0 => $"+{Delta}", < 0 => $"{Delta}", _ => "" };
    [JsonIgnore] public bool IsDone => Percent >= 100;
    /// <summary>Vòng Pomodoro ghi thẳng cho việc to (khi chưa có việc con).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PomodorosToday))]
    [property: JsonIgnore]
    private int _ownPomodorosToday;

    [JsonIgnore] public int PomodorosToday => OwnPomodorosToday + Children.Sum(c => c.PomodorosToday);

    /// <summary>Có làm hôm nay không (tick ở kế hoạch buổi sáng).</summary>
    [JsonIgnore]
    public bool IsPlanned
    {
        get => Target is not null;
        set
        {
            if (value == IsPlanned) return;
            Target = value ? SuggestedTarget ?? Math.Min(100, RoundUp5(Percent + 10)) : null;
        }
    }

    [JsonIgnore]
    public int TargetValue
    {
        get => Target ?? Percent;
        set => Target = Math.Clamp(value, 0, 100);
    }

    [JsonIgnore] public bool TargetMet => Target is null || Percent >= Target;
    [JsonIgnore] public string TargetText => Target is null ? "" : $"mục tiêu {Target}%";

    [JsonIgnore]
    public string DeadlineText
    {
        get => Deadline?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "";
        set
        {
            var text = (value ?? "").Trim();
            if (text.Length == 0) Deadline = null;
            else if (ParseDate(text) is DateTime date) Deadline = date;
            else OnPropertyChanged(nameof(DeadlineText)); // gõ sai thì trả lại giá trị cũ
        }
    }

    public static int RoundUp5(int value) => (value + 4) / 5 * 5;

    /// <summary>Nhận "20/12", "20/12/2026", "20-12-26". Không ghi năm mà ngày đã qua thì hiểu là năm sau.</summary>
    public static DateTime? ParseDate(string text)
    {
        var parts = text.Split(new[] { '/', '-', '.', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is < 2 or > 3 ||
            !int.TryParse(parts[0], out var day) || !int.TryParse(parts[1], out var month)) return null;
        var year = DateTime.Today.Year;
        if (parts.Length == 3 && int.TryParse(parts[2], out var y)) year = y < 100 ? 2000 + y : y;
        try
        {
            var date = new DateTime(year, month, day);
            if (parts.Length == 2 && date < DateTime.Today.AddDays(-30)) date = date.AddYears(1);
            return date;
        }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    /// <summary>Gắn theo dõi việc con (gọi sau khi đọc từ file hoặc tạo mới) để % việc to tự cập nhật.</summary>
    public void Attach()
    {
        Children.CollectionChanged -= OnChildrenChanged;
        Children.CollectionChanged += OnChildrenChanged;
        foreach (var child in Children)
        {
            child.PropertyChanged -= OnChildChanged;
            child.PropertyChanged += OnChildChanged;
        }
        RaisePercent();
    }

    private void OnChildrenChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (DayTask child in e.NewItems ?? Array.Empty<DayTask>()) child.PropertyChanged += OnChildChanged;
        foreach (DayTask child in e.OldItems ?? Array.Empty<DayTask>()) child.PropertyChanged -= OnChildChanged;
        OnPropertyChanged(nameof(HasChildren));
        RaisePercent();
    }

    private void OnChildChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DayTask.Percent)) RaisePercent();
        else if (e.PropertyName == nameof(DayTask.PomodorosToday)) OnPropertyChanged(nameof(PomodorosToday));
    }

    partial void OnManualPercentChanged(int value) => RaisePercent();

    partial void OnMissReasonChanged(string? value)
    {
        foreach (var option in ReasonOptions) option.Notify();
    }

    private void RaisePercent()
    {
        OnPropertyChanged(nameof(Percent));
        OnPropertyChanged(nameof(Delta));
        OnPropertyChanged(nameof(DeltaText));
        OnPropertyChanged(nameof(IsDone));
        OnPropertyChanged(nameof(TargetMet));
        if (Target is null) OnPropertyChanged(nameof(TargetValue));
    }

    [RelayCommand]
    private void SetTarget(string? delta)
    {
        if (int.TryParse(delta, out var d)) TargetValue = TargetValue + d;
    }
}

/// <summary>Việc phát sinh trong ngày (sếp giao gấp, sửa bản vẽ...): ghi số phút đã mất.</summary>
public sealed partial class Interruption : ObservableObject
{
    [ObservableProperty] private string _name = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MinutesText))]
    private int _minutes;

    public DateTime Time { get; set; } = DateTime.Now;

    [JsonIgnore]
    public string MinutesText => Minutes >= 60 ? $"{Minutes / 60} giờ{(Minutes % 60 > 0 ? $" {Minutes % 60}'" : "")}" : $"{Minutes} phút";

    [RelayCommand]
    private void AddMinutes(string? amount)
    {
        if (int.TryParse(amount, out var m)) Minutes = Math.Max(0, Minutes + m);
    }
}

/// <summary>% của một việc to vào cuối một ngày, để tính tốc độ thật.</summary>
public sealed record ProgressPoint(DateTime Date, string ProjectId, int Percent);

/// <summary>Toàn bộ dữ liệu của Trợ lý ngày, lưu ở %AppData%\DynamicIsland\day.json.</summary>
public sealed class DayState
{
    public int Version { get; set; } = 2;

    public List<DayProject> Projects { get; set; } = [];

    /// <summary>Việc phát sinh của ngày Day.</summary>
    public List<Interruption> Interruptions { get; set; } = [];

    public List<ProgressPoint> History { get; set; } = [];

    /// <summary>Ngày mà các StartPercent, mục tiêu, việc phát sinh thuộc về. Sang ngày mới thì chốt ngày cũ.</summary>
    public DateTime Day { get; set; } = DateTime.Today;

    /// <summary>Ngày đã bấm "Bắt đầu ngày" (đã đặt kế hoạch).</summary>
    public DateTime? StartedOn { get; set; }

    /// <summary>Ngày đã lưu tổng kết.</summary>
    public DateTime? SummarizedOn { get; set; }

    public string Note { get; set; } = "";

    /// <summary>Đã chuyển dữ liệu tab Việc cũ (tasks.json) sang.</summary>
    public bool WorkImported { get; set; }

    /// <summary>Danh sách việc phẳng của bản 0.6, chỉ đọc để chuyển sang việc to.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<DayTask>? Tasks { get; set; }
}

public enum DayMode
{
    /// <summary>Trong ngày.</summary>
    Working,
    /// <summary>Đầu ngày: chờ đặt kế hoạch và bấm "Bắt đầu ngày".</summary>
    Morning,
    /// <summary>Cuối ngày: chờ lưu tổng kết.</summary>
    Evening,
}

public enum DayPage
{
    Plan,
    Tasks,
    Summary,
}
