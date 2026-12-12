using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace DynamicIsland.Modules.Day;

/// <summary>Một đầu việc đang theo dõi: tên và % tự nhập. StartPercent là % lúc bắt đầu ngày, để tính hôm nay làm thêm bao nhiêu.</summary>
public sealed partial class DayTask : ObservableObject
{
    [ObservableProperty] private string _name = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Delta), nameof(DeltaText), nameof(IsDone))]
    private int _percent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Delta), nameof(DeltaText))]
    private int _startPercent;

    public DateTime Created { get; set; } = DateTime.Now;

    [JsonIgnore] public int Delta => Percent - StartPercent;
    [JsonIgnore] public string DeltaText => Delta switch { > 0 => $"+{Delta}", < 0 => $"{Delta}", _ => "" };
    [JsonIgnore] public bool IsDone => Percent >= 100;
}

/// <summary>Toàn bộ dữ liệu của Trợ lý ngày, lưu ở %AppData%\DynamicIsland\day.json.</summary>
public sealed class DayState
{
    public List<DayTask> Tasks { get; set; } = [];

    /// <summary>Ngày mà các StartPercent thuộc về. Sang ngày mới thì chốt ngày cũ và lấy mốc mới.</summary>
    public DateTime Day { get; set; } = DateTime.Today;

    /// <summary>Ngày đã bấm "Bắt đầu ngày" (đã xem báo cáo đầu ngày).</summary>
    public DateTime? StartedOn { get; set; }

    /// <summary>Ngày đã lưu tổng kết.</summary>
    public DateTime? SummarizedOn { get; set; }

    /// <summary>Ghi chú của ngày Day.</summary>
    public string Note { get; set; } = "";
}

public enum DayMode
{
    /// <summary>Trong ngày: cập nhật việc, %.</summary>
    Working,
    /// <summary>Đầu ngày: báo việc đang làm, chờ bấm "Bắt đầu ngày".</summary>
    Morning,
    /// <summary>Cuối ngày: nhắc cập nhật % và lưu tổng kết.</summary>
    Evening,
}
