using System.IO;
using System.Text.Json;
using DynamicIsland.Core;
using DynamicIsland.Modules.Work;

namespace DynamicIsland.Modules.Day;

/// <summary>Chuyển dữ liệu cũ sang việc to / việc con, mỗi nguồn một lần.</summary>
internal static class DayMigration
{
    private static readonly string WorkFile = Path.Combine(SettingsStore.Folder, "tasks.json");

    public static void Run(DayState state)
    {
        // Bản 0.6: mỗi việc phẳng thành một việc to (chưa có việc con, giữ nguyên %).
        if (state.Tasks is { Count: > 0 } flat)
        {
            foreach (var task in flat)
                state.Projects.Add(new DayProject
                {
                    Name = task.Name,
                    ManualPercent = task.Percent,
                    StartPercent = task.StartPercent,
                    Created = task.Created,
                });
        }
        state.Tasks = null;

        if (state.WorkImported) return;
        state.WorkImported = true;
        foreach (var project in FromWorkTab()) state.Projects.Add(project);
    }

    /// <summary>
    /// Tab Việc cũ: mỗi nhóm (vd. Staircase Model · ST-A2) thành một việc to, mỗi đầu việc thành việc con,
    /// việc đã xong = 100%. Nhóm đã xong hết thì bỏ qua. Chưa từng mở tab Việc thì lấy dữ liệu ban đầu của tab đó.
    /// </summary>
    private static IEnumerable<DayProject> FromWorkTab()
    {
        WorkData data;
        try
        {
            data = File.Exists(WorkFile)
                ? JsonSerializer.Deserialize<WorkData>(File.ReadAllText(WorkFile)) ?? new WorkData()
                : WorkSeed.Create();
        }
        catch (Exception ex)
        {
            Log.Error("Không đọc được tasks.json để chuyển sang Trợ lý ngày", ex);
            yield break;
        }

        foreach (var list in data.Lists)
        {
            var groups = list.Groups.Concat(list.Items.Select(i => i.Group)).Distinct().ToList();
            foreach (var group in groups)
            {
                var items = list.Items.Where(i => i.Group == group).ToList();
                if (items.Count == 0 || items.All(i => i.Done)) continue;
                var name = group.Length == 0 ? list.Name : $"{list.Name} · {group}";
                var project = new DayProject { Name = name };
                foreach (var item in items)
                {
                    var percent = item.Done ? 100 : 0;
                    project.Children.Add(new DayTask
                    {
                        Name = item.Waiting ? $"{item.Text} (chờ)" : item.Text,
                        Percent = percent,
                        StartPercent = percent,
                        Created = item.Created,
                    });
                }
                project.StartPercent = project.Percent;
                yield return project;
            }
        }
    }
}
