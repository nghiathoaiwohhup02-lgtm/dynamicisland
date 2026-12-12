using System.Globalization;
using System.IO;
using System.Text;
using DynamicIsland.Core;

namespace DynamicIsland.Modules.Day;

/// <summary>Số liệu tự gom trong ngày từ các tab khác.</summary>
public sealed record DayStats(int Pomodoro, int Water, int Sync);

/// <summary>
/// Ghi tổng kết ra hai file CSV (UTF-8 có BOM để Excel đọc đúng tiếng Việt) trong DailyReportFolder:
/// tong-ket-ngay.csv mỗi ngày một dòng; tong-ket-viec.csv mỗi việc to và việc con có làm trong ngày, mỗi việc phát sinh một dòng.
/// Lưu lại trong cùng ngày thì thay các dòng cũ của ngày đó.
/// </summary>
public static class DayReport
{
    public const string DaysFile = "tong-ket-ngay.csv";
    public const string TasksFile = "tong-ket-viec.csv";

    private const string DaysHeader =
        "Ngay,Thu,ViecToHomNay,DatMucTieu,TangThem(%),PhatSinh,PhatSinh(phut),Pomodoro,CocNuoc,LanSync,GhiChu,Cach";
    private const string TasksHeader =
        "Ngay,Loai,ViecTo,Viec,DauNgay(%),CuoiNgay(%),TangThem(%),MucTieu(%),Dat,LyDo,HanChot,NgayXong,DuBao,Pomodoro,Phut";

    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly Encoding Utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    public static string Folder(AppSettings settings) => Environment.ExpandEnvironmentVariables(settings.DailyReportFolder);

    public static DayStats CollectStats(DateTime day) => new(
        ActivityLog.CountOn(ActivityLog.Pomodoro, day),
        ActivityLog.CountOn(Water.WaterLog.FilePath, day),
        ActivityLog.CountOn(ActivityLog.Sync, day));

    /// <summary>Ghi tổng kết của <paramref name="day"/>. Trả về false nếu không ghi được (file đang mở trong Excel...).</summary>
    public static bool Write(AppSettings settings, DateTime day, DayState state, bool automatic)
    {
        var stats = CollectStats(day);
        var date = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var planned = state.Projects.Where(p => p.IsPlanned).ToList();
        var interruptions = state.Interruptions;

        var dayRow = Row(
            date, Vietnamese.DateTimeFormat.GetDayName(day.DayOfWeek), planned.Count, $"{planned.Count(p => p.TargetMet)}/{planned.Count}",
            state.Projects.Sum(p => Math.Max(0, p.Delta)), interruptions.Count, interruptions.Sum(i => i.Minutes),
            stats.Pomodoro, stats.Water, stats.Sync, state.Note.Trim(), automatic ? "Tự lưu" : "Bấm lưu");

        var rows = new List<string>();
        // Chỉ ghi việc to có làm hôm nay (có mục tiêu, có tăng/giảm % hoặc có Pomodoro) cho file gọn.
        foreach (var p in state.Projects.Where(p => p.IsPlanned || p.Delta != 0 || p.PomodorosToday > 0))
        {
            var dat = p.Target is null ? "" : p.TargetMet ? "Đạt" : "Chưa đạt";
            rows.Add(Row(date, "Task", p.Name, "", p.StartPercent, p.Percent, p.Delta, p.Target?.ToString() ?? "", dat,
                p.TargetMet ? "" : p.MissReason ?? "", p.DeadlineText, p.CompletedDateText, p.ForecastText, p.PomodorosToday, ""));
            foreach (var c in p.Children.Where(c => c.Delta != 0 || c.PomodorosToday > 0))
                rows.Add(Row(date, "Việc con", p.Name, c.Name, c.StartPercent, c.Percent, c.Delta, "", "", "", "",
                    c.CompletedOn?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "", "", c.PomodorosToday, ""));
        }
        foreach (var i in interruptions)
            rows.Add(Row(date, "Phát sinh", "", i.Name, "", "", "", "", "", "", "", "", "", "", i.Minutes));

        try
        {
            var folder = Folder(settings);
            Directory.CreateDirectory(folder);
            Replace(Path.Combine(folder, DaysFile), DaysHeader, date, [dayRow]);
            Replace(Path.Combine(folder, TasksFile), TasksHeader, date, rows);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error("Không ghi được file tổng kết ngày", ex);
            return false;
        }
    }

    private static string Row(params object[] values) =>
        string.Join(",", values.Select(v => Csv.Quote(Convert.ToString(v, CultureInfo.InvariantCulture) ?? "")));

    private static void Replace(string path, string header, string date, IEnumerable<string> rows)
    {
        var existing = File.Exists(path) ? File.ReadAllLines(path, Encoding.UTF8) : [];
        if (existing.Length > 0 && existing[0].TrimStart('﻿') != header)
        {
            // File của bản cũ có cột khác: cất riêng, bắt đầu file mới.
            File.Copy(path, Path.ChangeExtension(path, ".ban-cu.csv"), overwrite: true);
            existing = [];
        }
        var kept = existing.Skip(1).Where(l => l.Length > 0 && !l.StartsWith(date + ",", StringComparison.Ordinal));
        var lines = kept.Concat(rows).OrderBy(l => l[..Math.Min(10, l.Length)], StringComparer.Ordinal).Prepend(header);
        File.WriteAllLines(path, lines, Utf8Bom);
    }
}
