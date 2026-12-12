using CommunityToolkit.Mvvm.ComponentModel;

namespace DynamicIsland.Core;

/// <summary>Một việc có thể chọn để làm Pomodoro.</summary>
public sealed record FocusOption(string Id, string Name);

/// <summary>
/// "Đang làm việc gì": Trợ lý ngày cung cấp danh sách việc, Pomodoro ghi vòng đã xong cho việc đang chọn.
/// Hai module không biết nhau, chỉ gặp nhau qua đối tượng này (nằm trong <see cref="IslandContext"/>).
/// </summary>
public sealed partial class WorkFocus : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Label))]
    private FocusOption? _current;

    /// <summary>Trợ lý ngày gán: danh sách việc đang mở, việc hôm nay đứng trước.</summary>
    public Func<IReadOnlyList<FocusOption>>? Options { get; set; }

    /// <summary>Pomodoro gán: bắt đầu một vòng tập trung (không làm gì nếu đang chạy).</summary>
    public Action? StartPomodoro { get; set; }

    public string Label => Current is null ? "Chưa chọn việc" : Current.Name;

    /// <summary>Chuyển sang việc kế tiếp trong danh sách, hết thì quay về "chưa chọn".</summary>
    public void Next()
    {
        var options = Options?.Invoke() ?? [];
        if (options.Count == 0)
        {
            Current = null;
            return;
        }
        var index = Current is null ? -1 : options.ToList().FindIndex(o => o.Id == Current.Id);
        Current = index + 1 < options.Count ? options[index + 1] : null;
    }

    /// <summary>Tên việc đổi (sửa trong Trợ lý ngày) thì cập nhật nhãn; việc bị xóa thì bỏ chọn.</summary>
    public void Refresh()
    {
        if (Current is null) return;
        var match = (Options?.Invoke() ?? []).FirstOrDefault(o => o.Id == Current.Id);
        if (match is null || match.Name != Current.Name) Current = match;
    }
}
