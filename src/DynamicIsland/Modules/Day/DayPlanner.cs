namespace DynamicIsland.Modules.Day;

/// <summary>
/// Tính tốc độ thật của việc to từ lịch sử % cuối mỗi ngày, rồi dự báo ngày xong,
/// cảnh báo trễ hạn và gợi ý mục tiêu cho ngày làm việc kế tiếp.
/// </summary>
public static class DayPlanner
{
    /// <summary>Chỉ nhìn 3 tuần gần nhất: tốc độ cũ quá không còn đúng.</summary>
    private const int WindowDays = 21;

    public static bool IsWorkday(DateTime day, bool weekdaysOnly) =>
        !weekdaysOnly || day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);

    /// <summary>Số ngày làm việc trong khoảng (from, to].</summary>
    public static int WorkdaysBetween(DateTime from, DateTime to, bool weekdaysOnly)
    {
        var count = 0;
        for (var d = from.Date.AddDays(1); d <= to.Date; d = d.AddDays(1))
            if (IsWorkday(d, weekdaysOnly)) count++;
        return count;
    }

    public static DateTime AddWorkdays(DateTime from, int days, bool weekdaysOnly)
    {
        var d = from.Date;
        while (days > 0)
        {
            d = d.AddDays(1);
            if (IsWorkday(d, weekdaysOnly)) days--;
        }
        return d;
    }

    /// <summary>% tăng trung bình mỗi ngày làm việc; null nếu chưa đủ dữ liệu hoặc chưa tiến triển.</summary>
    public static double? DailyGain(IEnumerable<ProgressPoint> history, DayProject project, DateTime today, bool weekdaysOnly)
    {
        var points = history
            .Where(p => p.ProjectId == project.Id && p.Date.Date < today.Date && p.Date >= today.AddDays(-WindowDays))
            .OrderBy(p => p.Date)
            .Select(p => (p.Date.Date, p.Percent))
            .ToList();
        // Mốc đầu: % trước ngày đầu tiên có dữ liệu không biết, nên dùng các điểm cuối ngày và % hiện tại hôm nay.
        points.Add((today.Date, project.Percent));
        if (points.Count < 2) return null;

        var first = points[0];
        var last = points[^1];
        var days = WorkdaysBetween(first.Date, last.Date, weekdaysOnly);
        if (days <= 0) return null;
        var gain = (double)(last.Percent - first.Percent) / days;
        return gain > 0 ? gain : null;
    }

    /// <summary>Tính lại dự báo, cảnh báo và gợi ý cho một việc to.</summary>
    public static void Refresh(DayProject project, IEnumerable<ProgressPoint> history, DateTime today, bool weekdaysOnly)
    {
        var percent = project.Percent;
        var gain = DailyGain(history, project, today, weekdaysOnly);
        var parts = new List<string>();
        var atRisk = false;

        // Tốc độ cần để kịp hạn (tính cả hôm nay nếu hôm nay là ngày làm việc).
        double? required = null;
        if (project.Deadline is DateTime deadline && percent < 100)
        {
            var left = WorkdaysBetween(today.AddDays(-1), deadline, weekdaysOnly);
            if (deadline.Date < today.Date)
            {
                parts.Add($"Quá hạn {(today.Date - deadline.Date).Days} ngày");
                atRisk = true;
            }
            else
            {
                parts.Add($"Hạn {deadline:dd/MM} (còn {left} ngày làm)");
                if (left > 0) required = (100.0 - percent) / left;
            }
        }

        if (percent >= 100)
        {
            // Sớm/trễ so với hạn đã có trên nhãn "Xong …" (cam nếu trễ).
            parts.Add($"Hoàn thành {project.CompletedOn ?? today:dd/MM/yyyy}" + (project.Deadline is DateTime due ? $" · hạn {due:dd/MM}" : ""));
            atRisk = project.IsLate;
        }
        else if (gain is double g)
        {
            var finish = AddWorkdays(today, Math.Max(0, (int)Math.Ceiling((100 - percent) / g) - 1), weekdaysOnly);
            var forecast = $"Dự kiến xong {finish:dd/MM} (~{g:0.#}%/ngày)";
            if (project.Deadline is DateTime d && finish > d.Date)
            {
                forecast += $", trễ {WorkdaysBetween(d, finish, weekdaysOnly)} ngày làm";
                atRisk = true;
            }
            parts.Add(forecast);
        }
        else parts.Add("Chưa đủ dữ liệu để dự báo");

        project.ForecastText = string.Join(" · ", parts);
        project.IsAtRisk = atRisk;

        // Gợi ý: theo tốc độ thật, nhưng không thấp hơn tốc độ cần để kịp hạn.
        var pace = Math.Max(gain ?? 0, required ?? 0);
        project.SuggestedTarget = pace > 0 && percent < 100 ? Math.Min(100, DayProject.RoundUp5(percent + (int)Math.Ceiling(pace))) : null;
        project.SuggestionText = project.SuggestedTarget is int s
            ? $"Gợi ý {s}%{(required is double r && r >= (gain ?? 0) ? " để kịp hạn" : " theo tốc độ thật")}"
            : "";
    }

    /// <summary>Ghi % cuối ngày của từng việc to vào lịch sử (thay điểm cũ cùng ngày), giữ 90 ngày.</summary>
    public static void Record(DayState state, DateTime day)
    {
        state.History.RemoveAll(p => p.Date.Date == day.Date || p.Date < day.AddDays(-90));
        state.History.AddRange(state.Projects.Select(p => new ProgressPoint(day.Date, p.Id, p.Percent)));
    }
}
