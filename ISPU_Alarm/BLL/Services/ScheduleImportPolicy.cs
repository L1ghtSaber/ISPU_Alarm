using ISPU_Alarm.AppCore.Interfaces.Errors;
using ISPU_Alarm.AppCore.Helpers;
using ISPU_Alarm.AppCore.Interfaces.DTO;

namespace ISPU_Alarm.BLL.Services;

internal static class ScheduleImportPolicy
{
    internal static bool DisableObsolete(bool hasAlarm)
        => !hasAlarm;

    internal static (ImportSummaryDto Summary, List<ImportPageDto> Pages) Prepare(
        ScheduleDownloadDto download, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(download);
        if (string.IsNullOrWhiteSpace(download.ScheduleType))
            throw new AppInputException(AppErrorCode.SCHEDULE_TYPE_REQUIRED);

        var pages = new List<ImportPageDto>();
        bool incomplete = download.IsPartial;
        int count = 0;
        foreach (var page in download.Pages)
        {
            if (page.ParseWarning != null || page.Slots is not { Count: > 0 } ||
                string.IsNullOrWhiteSpace(page.Owner.Name))
            {
                incomplete = true;
                continue;
            }

            var owner = page.Owner with { Name = Normalize(page.Owner.Name, !download.IsTeacher) };
            if (!download.IsTeacher && !IsGroup(owner.Name))
            {
                incomplete = true;
                continue;
            }
            var slots = new List<ScheduleSlotDto>();
            var positions = new HashSet<(DateOnly? Date, int Week, int Day, int Number)>();
            foreach (var slot in page.Slots)
            {
                if (slot.Day is < 1 or > 7 || slot.Number is < 1 or > 7 || slot.Week < 1 ||
                    (slot.Week > 2 && slot.Date == null) || slot.RowSpan < 1 ||
                    slot.StartTime < TimeSpan.Zero || slot.EndTime > TimeSpan.FromDays(1) ||
                    (slot.EndTime <= slot.StartTime && (slot.StartTime != default || slot.EndTime != default)) ||
                    slot.Date < page.Period?.Start || slot.Date > page.Period?.End)
                {
                    incomplete = true;
                    continue;
                }
                var lessons = new List<ScheduleLessonDto>();
                if (slot.Lessons.Count == 0 && !string.IsNullOrWhiteSpace(slot.Text))
                {
                    incomplete = true;
                    lessons.Add(new("", LessonTypeNormalizer.Parse(slot.Kind), slot.Kind,
                        download.IsTeacher ? [owner.Name] : [], download.IsTeacher ? [] : [owner.Name],
                        "", "", slot.Text, false));
                }
                foreach (var item in slot.Lessons)
                {
                    string source = string.IsNullOrWhiteSpace(item.SourceText) ? slot.Text : item.SourceText;
                    if (string.IsNullOrWhiteSpace(source) && string.IsNullOrWhiteSpace(item.Subject))
                    {
                        incomplete = true;
                        continue;
                    }
                    var teachers = item.Teachers.Select(x => Normalize(x, false)).Where(x => x.Length > 0).ToList();
                    var groups = item.Groups.Select(x => Normalize(x, true)).Where(x => x.Length > 0).ToList();
                    if (download.IsTeacher) teachers = [owner.Name];
                    else groups = [owner.Name];
                    bool valid = item.IsRecognized && !string.IsNullOrWhiteSpace(item.Subject) &&
                        groups.Count > 0 && groups.All(IsGroup);
                    if (!valid)
                    {
                        incomplete = true;
                        groups.RemoveAll(x => !IsGroup(x));
                        if (string.IsNullOrWhiteSpace(source)) source = item.Subject;
                    }
                    lessons.Add(item with { Teachers = teachers, Groups = groups, Subject = item.Subject.Trim(),
                        SourceText = source, IsRecognized = valid });
                }
                if (lessons.Count == 0)
                {
                    incomplete = true;
                    continue;
                }

                int week = slot.Week;
                if (slot.Date is DateOnly date && page.Period is { Start: DateOnly start, FirstAcademicWeek: int first })
                {
                    int monday = start.DayNumber - ((int)start.DayOfWeek + 6) % 7;
                    week = 1 + ((first - 1 + (date.DayNumber - monday) / 7) % 2);
                }
                else if (week > 2) week = 1 + (week - 1) % 2;
                if (slot.IsContinuation && !slots.Any(s => !s.IsContinuation && s.Week == week &&
                    s.Date == slot.Date && s.Day == slot.Day && s.Number < slot.Number &&
                    s.Number + s.RowSpan > slot.Number))
                {
                    incomplete = true;
                    continue;
                }
                if (!positions.Add((slot.Date, week, slot.Day, slot.Number)))
                    throw new AppErrorException(AppErrorCode.DUPLICATE_SCHEDULE_POSITION);
                slots.Add(slot with { Week = week, Lessons = lessons });
                if (!slot.IsContinuation) count += lessons.Count;
            }

            if (slots.Count == 0) continue;
            var basis = page.Period?.Start ?? slots[0].Date ?? today;
            var (year, term) = SemesterCalendar.ForDownload(basis, today);
            pages.Add(new(owner, page.Period, year, term, slots));
        }
        return (new(pages.Count, count, incomplete), pages);
    }

    private static bool IsGroup(string value)
        => value.Length >= 3 && value[0] is >= '1' and <= '5' && value[1] == '-';

    private static string Normalize(string text, bool student)
    {
        try { return QuestionnaireTargetNormalizer.Normalize(text, student); }
        catch (AppInputException) { return text.Trim(); }
    }
}
