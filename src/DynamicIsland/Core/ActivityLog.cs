using System.Globalization;
using System.IO;

namespace DynamicIsland.Core;

/// <summary>
/// Sổ ghi thời điểm các hoạt động (xong một vòng Pomodoro, một lần Sync...) vào file CSV
/// trong %AppData%\DynamicIsland. Cột đầu là thời gian, các cột sau tùy hoạt động
/// (Pomodoro: Id và tên việc đang làm). Trợ lý ngày đọc lại để tổng kết.
/// </summary>
public static class ActivityLog
{
    public const string Pomodoro = "pomodoro.csv";
    public const string Sync = "sync.csv";

    private const string Format = "yyyy-MM-dd HH:mm:ss";

    /// <summary>Một dòng đã đọc: thời điểm và các cột còn lại.</summary>
    public sealed record Entry(DateTime Time, IReadOnlyList<string> Fields)
    {
        public string Field(int index) => index < Fields.Count ? Fields[index] : "";
    }

    public static string PathOf(string file) => Path.IsPathRooted(file) ? file : Path.Combine(SettingsStore.Folder, file);

    public static void Append(string file, DateTime time, params string[] fields)
    {
        try
        {
            var path = PathOf(file);
            Directory.CreateDirectory(SettingsStore.Folder);
            if (!File.Exists(path)) File.WriteAllText(path, "time" + Environment.NewLine);
            var line = string.Join(",", fields.Select(Csv.Quote).Prepend(time.ToString(Format, CultureInfo.InvariantCulture)));
            File.AppendAllText(path, line + Environment.NewLine);
        }
        catch (Exception ex)
        {
            Log.Error($"Không ghi được {file}", ex);
        }
    }

    /// <summary>Các dòng từ ngày <paramref name="from"/> trở đi. Nhận cả đường dẫn đầy đủ (vd. water.csv của tab Uống nước).</summary>
    public static List<Entry> ReadSince(string file, DateTime from)
    {
        var path = PathOf(file);
        var result = new List<Entry>();
        try
        {
            if (!File.Exists(path)) return result;
            foreach (var line in File.ReadLines(path))
            {
                var fields = Csv.Split(line);
                if (fields.Count == 0 ||
                    !DateTime.TryParse(fields[0].Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ||
                    t < from.Date) continue;
                result.Add(new Entry(t, fields.Skip(1).ToList()));
            }
        }
        catch (Exception ex)
        {
            Log.Error($"Không đọc được {Path.GetFileName(path)}", ex);
        }
        return result;
    }

    public static int CountOn(string file, DateTime day) => ReadSince(file, day).Count(e => e.Time.Date == day.Date);
}

/// <summary>Đọc ghi một dòng CSV đơn giản (dấu phẩy, ngoặc kép).</summary>
public static class Csv
{
    public static string Quote(string value) =>
        value.IndexOfAny([',', '"', '\n', '\r']) >= 0
            ? "\"" + value.Replace("\"", "\"\"").Replace("\r", "").Replace('\n', ' ') + "\""
            : value;

    public static List<string> Split(string line)
    {
        var fields = new List<string>();
        var current = new System.Text.StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { current.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else current.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { fields.Add(current.ToString()); current.Clear(); }
            else current.Append(c);
        }
        fields.Add(current.ToString());
        return fields;
    }
}
