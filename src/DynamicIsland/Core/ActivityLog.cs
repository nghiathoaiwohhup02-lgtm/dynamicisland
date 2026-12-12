using System.Globalization;
using System.IO;

namespace DynamicIsland.Core;

/// <summary>
/// Sổ ghi thời điểm các hoạt động (xong một vòng Pomodoro, một lần Sync...) vào file CSV
/// trong %AppData%\DynamicIsland, mỗi dòng một mốc thời gian. Trợ lý ngày đọc lại để tổng kết.
/// </summary>
public static class ActivityLog
{
    public const string Pomodoro = "pomodoro.csv";
    public const string Sync = "sync.csv";

    private const string Format = "yyyy-MM-dd HH:mm:ss";

    public static string PathOf(string file) => Path.Combine(SettingsStore.Folder, file);

    public static void Append(string file, DateTime time)
    {
        try
        {
            var path = PathOf(file);
            Directory.CreateDirectory(SettingsStore.Folder);
            if (!File.Exists(path)) File.WriteAllText(path, "time" + Environment.NewLine);
            File.AppendAllText(path, time.ToString(Format, CultureInfo.InvariantCulture) + Environment.NewLine);
        }
        catch (Exception ex)
        {
            Log.Error($"Không ghi được {file}", ex);
        }
    }

    /// <summary>Đếm số mốc trong ngày. Nhận cả đường dẫn đầy đủ (vd. water.csv của tab Uống nước).</summary>
    public static int CountOn(string file, DateTime day)
    {
        var path = Path.IsPathRooted(file) ? file : PathOf(file);
        try
        {
            if (!File.Exists(path)) return 0;
            return File.ReadLines(path).Count(line =>
                DateTime.TryParse(line.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) && t.Date == day.Date);
        }
        catch (Exception ex)
        {
            Log.Error($"Không đọc được {Path.GetFileName(path)}", ex);
            return 0;
        }
    }
}
