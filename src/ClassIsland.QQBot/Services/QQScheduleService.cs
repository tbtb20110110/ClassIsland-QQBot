using System.Globalization;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Shared.Models.Profile;

namespace ClassIsland.QQBot.Services;

/// <summary>
/// Reads the active ClassIsland profile and timetable. No schedule data is copied
/// into the bot's own storage; queries always use ClassIsland's current profile.
/// </summary>
public sealed class QQScheduleService(ILessonsService lessonsService, IProfileService profileService)
{
    public string GetCurrentStatus()
    {
        if (!lessonsService.IsClassPlanLoaded || lessonsService.CurrentClassPlan is null)
            return "当前没有加载课表。";

        var now = DateTime.Now;
        var item = lessonsService.CurrentTimeLayoutItem;
        var subject = lessonsService.CurrentSubject?.Name;
        var state = lessonsService.CurrentState.ToString();

        var lines = new List<string>
        {
            $"当前状态：{state}",
            $"当前课程：{(string.IsNullOrWhiteSpace(subject) ? "未安排" : subject)}"
        };

        if (item != TimeLayoutItem.Empty)
            lines.Add($"时间：{item.StartTime:hh\\:mm}–{item.EndTime:hh\\:mm}");

        var nextItem = lessonsService.NextClassTimeLayoutItem;
        var nextSubject = lessonsService.NextClassSubject?.Name;
        if (nextItem != TimeLayoutItem.Empty && !string.IsNullOrWhiteSpace(nextSubject))
            lines.Add($"下一节：{nextSubject}（{nextItem.StartTime:hh\\:mm}–{nextItem.EndTime:hh\\:mm}）");

        return $"📚 {now:yyyy年M月d日} 课程状态\n" + string.Join("\n", lines);
    }

    public string GetSchedule(DateTime date)
    {
        var plan = lessonsService.GetClassPlanByDate(date.Date);
        if (plan is null)
            return $"📚 {date:yyyy年M月d日}没有匹配到课表。";

        var classItems = plan.ValidTimeLayoutItems
            .Where(x => x.TimeType == 0)
            .OrderBy(x => x.StartTime)
            .ToList();

        if (classItems.Count == 0)
            return $"📚 {date:yyyy年M月d日}课表“{plan.Name}”没有课程时间点。";

        var lines = new List<string>
        {
            $"📚 {date:yyyy年M月d日}课表：{plan.Name}"
        };

        for (var i = 0; i < classItems.Count; i++)
        {
            var item = classItems[i];
            var classInfo = i < plan.Classes.Count ? plan.Classes[i] : null;
            var subjectName = "未安排";
            var teacher = "";

            if (classInfo is not null &&
                profileService.Profile.Subjects.TryGetValue(classInfo.SubjectId, out var subject))
            {
                subjectName = string.IsNullOrWhiteSpace(subject.Name) ? "未命名科目" : subject.Name;
                teacher = subject.TeacherName;
            }

            var line = $"{i + 1}. {item.StartTime:hh\\:mm}–{item.EndTime:hh\\:mm}  {subjectName}";
            if (!string.IsNullOrWhiteSpace(teacher))
                line += $"（{teacher}）";
            if (classInfo?.IsChangedClass == true)
                line += " [临时调课]";
            lines.Add(line);
        }

        var result = string.Join("\n", lines);
        return result.Length <= 1800 ? result : result[..1790] + "\n…（内容过长，已截断）";
    }

    public bool TryParseDate(string? input, out DateTime date)
    {
        date = DateTime.Today;
        if (string.IsNullOrWhiteSpace(input) || input is "今天" or "今日")
            return true;
        if (input is "明天" or "明日")
        {
            date = DateTime.Today.AddDays(1);
            return true;
        }

        return DateTime.TryParseExact(
            input.Trim(),
            new[] { "yyyy-MM-dd", "yyyy/M/d", "M/d", "M-d" },
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out date);
    }
}
