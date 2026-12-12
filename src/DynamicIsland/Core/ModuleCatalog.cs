using DynamicIsland.Modules.Clipboard;
using DynamicIsland.Modules.Day;
using DynamicIsland.Modules.EmailReport;
using DynamicIsland.Modules.Files;
using DynamicIsland.Modules.Media;
using DynamicIsland.Modules.Notes;
using DynamicIsland.Modules.Overview;
using DynamicIsland.Modules.Pomodoro;
using DynamicIsland.Modules.QuickActions;
using DynamicIsland.Modules.SyncReminder;
using DynamicIsland.Modules.SystemStatus;
using DynamicIsland.Modules.Vitamin;
using DynamicIsland.Modules.Water;
using DynamicIsland.Modules.Work;

namespace DynamicIsland.Core;

public static class ModuleCatalog
{
    /// <summary>
    /// Các module theo thứ tự tab, trừ những module có Id nằm trong HiddenModules của cấu hình.
    /// Thêm module mới tại đây.
    /// </summary>
    public static IReadOnlyList<IIslandModule> Create(AppSettings settings)
    {
        // Tab bị ẩn thì không tạo module luôn: không chạy hẹn giờ, không đọc file, không tốn bộ nhớ.
        var hidden = new HashSet<string>(settings.HiddenModules, StringComparer.OrdinalIgnoreCase);
        return All.Where(entry => !hidden.Contains(entry.Id)).Select(entry => entry.Create()).ToList();
    }

    // Bản 0.6: chỉ giữ Tổng quan, Trợ lý ngày, Nhạc, Pomodoro, Nhắc Sync, Uống nước, Ghi chú.
    // Các tab dưới đây ẩn mặc định; xóa Id khỏi HiddenModules trong cấu hình là hiện lại.
    private const int LayoutVersion = 1;
    private static readonly string[] HiddenByDefault = ["report", "vitamin", "tasks", "files", "clipboard", "system", "quick"];

    /// <summary>Áp bộ tab mặc định một lần cho mỗi phiên bản bộ tab; sau đó người dùng sửa HiddenModules thoải mái.</summary>
    public static void ApplyDefaults(SettingsStore store)
    {
        var settings = store.Current;
        if (settings.ModuleLayoutVersion >= LayoutVersion) return;
        foreach (var id in HiddenByDefault)
            if (!settings.HiddenModules.Contains(id, StringComparer.OrdinalIgnoreCase))
                settings.HiddenModules.Add(id);
        settings.ModuleLayoutVersion = LayoutVersion;
        store.Save();
    }

    private static readonly (string Id, Func<IIslandModule> Create)[] All =
    [
        ("overview", () => new OverviewModule()),
        ("day", () => new DayModule()),
        ("report", () => new EmailReportModule()),
        ("media", () => new MediaModule()),
        ("pomodoro", () => new PomodoroModule()),
        ("sync", () => new SyncReminderModule()),
        ("water", () => new WaterModule()),
        ("vitamin", () => new VitaminModule()),
        ("tasks", () => new WorkModule()),
        ("notes", () => new NotesModule()),
        ("files", () => new FilesModule()),
        ("clipboard", () => new ClipboardModule()),
        ("system", () => new SystemStatusModule()),
        ("quick", () => new QuickActionsModule()),
    ];
}
