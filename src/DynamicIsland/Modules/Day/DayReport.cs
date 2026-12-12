using System.Globalization;
using System.IO;
using System.Text;
using DynamicIsland.Core;

namespace DynamicIsland.Modules.Day;

/// <summary>Số liệu tự gom trong ngày từ các tab khác.</summary>
public sealed record DayStats(int Pomodoro, int Water, int Sync);

/// <summary>
/// Ghi tổng kết ra hai file CSV (UTF-8 có BOM để Excel đọc đúng tiếng Việt) trong DailyReportFolder:
/// tong-ket-ngay.csv mỗi ngày một dòng, tong-ket-viec.csv mỗi việc mỗi ngày một dòng.
/// Lưu lại trong cùng ngày thì thay các dòng cũ của ngày đó.
/// </summary>
public static class DayReport
{
    public const string DaysFile = "tong-ket-ngay.csv";
    public const string TasksFile = "tong-ket-viec.csv";

    private const string DaysHeader = "Ngay,Thu,SoViec,ViecXong,TienDoTB(%),TangThem(%),Pomodoro,CocNuoc,LanSync,GhiChu,Cach";
    private const string TasksHeader = "Ngay,Viec,DauNgay(%),CuoiNgay(%),TangThem(%),TrangThai";
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly Encoding Utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    public static string Folder(AppSettings settings) => Environment.ExpandEnvironmentVariables(settings.DailyReportFolder);

    public static DayStats CollectStats(DateTime day) => new(
        ActivityLog.CountOn(ActivityLog.Pomodoro, day),
        ActivityLog.CountOn(Water.WaterLog.FilePath, day),
        ActivityLog.CountOn(ActivityLog.Sync, day));

    /// <summary>Ghi tổng kết của <paramref name="day"/>. Trả về false nếu không ghi được (file đang mở trong Excel...).</summary>
    public static bool Write(AppSettings settings, DateTime day, IReadOnlyList<DayTask> tasks, string note, bool automatic)
    {
        var stats = CollectStats(day);
        var date = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var average = tasks.Count == 0 ? 0 : (int)Math.Round(tasks.Average(t => t.Percent));
        var gained = tasks.Sum(t => Math.Max(0, t.Delta));

        var dayRow = string.Join(",",
            date, Vietnamese.DateTimeFormat.GetDayName(day.DayOfWeek), tasks.Count, tasks.Count(t => t.IsDone && t.Delta > 0),
            average, gained, stats.Pomodoro, stats.Water, stats.Sync, Quote(note.Trim()), automatic ? "Tự lưu" : "Bấm lưu");
        var taskRows = tasks.Select(t => string.Join(",",
            date, Quote(t.Name), t.StartPercent, t.Percent, t.Delta, t.IsDone ? "Xong" : "Đang làm"));

        try
        {
            var folder = Folder(settings);
            Directory.CreateDirectory(folder);
            Replace(Path.Combine(folder, DaysFile), DaysHeader, date, [dayRow]);
            Replace(Path.Combine(folder, TasksFile), TasksHeader, date, taskRows);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error("Không ghi được file tổng kết ngày", ex);
            return false;
        }
    }

    private static void Replace(string path, string header, string date, IEnumerable<string> rows)
    {
        var kept = File.Exists(path)
            ? File.ReadAllLines(path, Encoding.UTF8).Skip(1).Where(l => l.Length > 0 && !l.StartsWith(date + ",", StringComparison.Ordinal))
            : [];
        var lines = kept.Concat(rows).OrderBy(l => l[..Math.Min(10, l.Length)], StringComparer.Ordinal).Prepend(header);
        File.WriteAllLines(path, lines, Utf8Bom);
    }

    private static string Quote(string value) =>
        value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? "\"" + value.Replace("\"", "\"\"").Replace("\r", "").Replace('\n', ' ') + "\"" : value;
}
