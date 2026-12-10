using DynamicIsland.Core;
using Microsoft.Win32;

namespace DynamicIsland.Shell;

/// <summary>
/// Khởi động cùng Windows qua khóa Run của người dùng hiện tại (không cần quyền admin).
/// Tính cả công tắc ở Task Manager / Cài đặt → Ứng dụng → Khởi động (khóa StartupApproved).
/// </summary>
internal static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ValueName = "DynamicIsland";

    /// <summary>Tham số kèm lệnh trong khóa Run, để biết đảo được Windows mở lúc đăng nhập.</summary>
    public const string AutostartArgument = "--autostart";

    private static string? Command =>
        Environment.ProcessPath is { } path ? $"\"{path}\" {AutostartArgument}" : null;

    /// <summary>Windows có mở đảo khi đăng nhập không: có khóa Run và không bị tắt ở Task Manager.</summary>
    public static bool IsEnabled => RegisteredCommand is not null && !IsDisabledInTaskManager;

    private static string? RegisteredCommand
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) as string;
        }
    }

    // Byte đầu của giá trị StartupApproved: chẵn (02, 06) là bật, lẻ (03, 07) là đã tắt ở Task Manager.
    // Không có giá trị thì Windows coi là bật.
    private static bool IsDisabledInTaskManager
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(ApprovedKey);
            return key?.GetValue(ValueName) is byte[] { Length: > 0 } data && (data[0] & 1) == 1;
        }
    }

    public static void Set(bool enabled)
    {
        using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (enabled && Command is { } command) key.SetValue(ValueName, command);
            else key.DeleteValue(ValueName, throwOnMissingValue: false);
        }

        // Đã tắt ở Task Manager thì Windows bỏ qua khóa Run. Bật lại từ menu khay thì xóa dấu tắt đó
        // để Windows tính là bật; tắt thì dọn luôn cho sạch.
        using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
        approved?.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    /// <summary>
    /// Gọi mỗi lần mở đảo. Lần đầu: bật sẵn khởi động cùng Windows. Các lần sau, nếu đang bật thì trỏ khóa Run
    /// về file .exe đang chạy, vì mỗi bản tải về có tên riêng (DynamicIsland-0.5.1.exe) và bản cũ có thể đã bị xóa.
    /// Trả về true nếu vừa bật sẵn ở lần này.
    /// </summary>
    public static bool Sync(SettingsStore settings)
    {
        try
        {
            if (!settings.Current.StartupDefaultApplied)
            {
                settings.Current.StartupDefaultApplied = true;
                settings.Save();
                // Đã tắt ở Task Manager là người dùng chủ ý tắt: để nguyên.
                if (RegisteredCommand is null && !IsDisabledInTaskManager)
                {
                    Set(true);
                    Log.Info("Đã bật khởi động cùng Windows");
                    return true;
                }
            }

            // Chỉ sửa đường dẫn, không đụng tới công tắc ở Task Manager.
            if (RegisteredCommand is { } registered && Command is { } command && registered != command)
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKey);
                key.SetValue(ValueName, command);
                Log.Info($"Khởi động cùng Windows: đổi từ {registered} sang {command}");
            }
        }
        catch (Exception ex)
        {
            Log.Error("Không cập nhật được khởi động cùng Windows", ex);
        }
        return false;
    }
}
