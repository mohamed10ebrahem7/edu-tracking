using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public record GroupResult(bool Succeeded, string? Error = null, int GroupId = 0, string? Notice = null)
{
    public static GroupResult Fail(string error) => new(false, error);
    public static GroupResult Ok(int groupId = 0, string? notice = null) => new(true, null, groupId, notice);
}

/// <summary>
/// Everything that writes a class: creating it, re-stamping it, and moving students in and
/// out. A class is the unit a teacher schedules; each date it falls on becomes one
/// <see cref="TeacherSlot"/> plus one <see cref="Session"/>, which is what attendance and
/// reports later hang off.
/// </summary>
public sealed class ClassGroupSupport(IApplicationDbContext db, AccountManager accounts)
{
    /// <summary>A year of weekly meetings is plenty; beyond it the teacher is likely mistaken.</summary>
    internal const int MaxDateRangeDays = 400;

    internal const int MaxOccurrences = 500;

    /// <summary>
    /// The teacher's active subjects, plus <paramref name="keepSubjectId"/> (the subject of the
    /// class being edited) even when it has since been deactivated.
    /// </summary>
    public async Task<IReadOnlyList<SubjectChoice>> GetSubjectOptionsAsync(Guid teacherId, int? keepSubjectId = null) =>
        await db.TeacherSubjects
            .Where(ts => ts.TeacherId == teacherId && (ts.Subject.IsActive || ts.SubjectId == keepSubjectId))
            .OrderBy(ts => IsArabic ? ts.Subject.NameAr ?? ts.Subject.Name : ts.Subject.Name)
            .Select(ts => new SubjectChoice(ts.SubjectId, IsArabic ? ts.Subject.NameAr ?? ts.Subject.Name : ts.Subject.Name))
            .ToListAsync();

    public async Task<ClassGroupFormViewModel> FillChoicesAsync(
        Guid teacherId,
        ClassGroupFormViewModel form,
        string currentUserName)
    {
        if (form.Days.Count == 0)
        {
            form.Days = ClassGroupFormViewModel.EmptyWeek();
        }

        form.CurrentUserName = currentUserName;
        form.AvailableSubjects = await GetSubjectOptionsAsync(teacherId, form.Id > 0
            ? await db.ClassGroups.Where(g => g.Id == form.Id).Select(g => (int?)g.SubjectId).FirstOrDefaultAsync()
            : null);

        // The topbar line and the picker are the same list, so one query answers both.
        form.Subjects = form.AvailableSubjects.Count == 0
            ? null
            : string.Join(", ", form.AvailableSubjects.Select(s => s.Name));

        form.WorkingHours = await db.TeacherAvailabilities
            .Where(a => a.TeacherId == teacherId && a.IsActive)
            .OrderBy(a => a.DayOfWeek).ThenBy(a => a.StartTime)
            .Select(a => $"{Ui.DayName(a.DayOfWeek)} {a.StartTime:HH\\:mm} - {a.EndTime:HH\\:mm}")
            .ToListAsync();

        return form;
    }

    // ---------- membership ----------

    public Task<GroupResult> ApproveRequestAsync(Guid teacherId, long requestId, Guid actingUserId) =>
        accounts.InTransactionAsync(async () =>
        {
            var request = await db.BookingRequests
                .FirstOrDefaultAsync(r => r.Id == requestId && r.TeacherId == teacherId);

            if (request is null)
            {
                return GroupResult.Fail(T("That request no longer exists."));
            }

            if (request.Status != BookingRequestStatus.Pending)
            {
                return GroupResult.Fail(T("That request has already been decided."));
            }

            var member = await db.ClassGroupMembers
                .FirstOrDefaultAsync(m => m.ClassGroupId == request.ClassGroupId && m.StudentId == request.StudentId);

            var now = DateTime.UtcNow;

            if (member?.Status != MemberStatus.Active)
            {
                if (!await db.ClaimPlaceAsync(request.ClassGroupId))
                {
                    return GroupResult.Fail(T("The class filled up before this request could be approved."));
                }

                if (member is null)
                {
                    db.ClassGroupMembers.Add(new ClassGroupMember
                    {
                        ClassGroupId = request.ClassGroupId,
                        StudentId = request.StudentId,
                        Status = MemberStatus.Active,
                        JoinedAtUtc = now
                    });
                }
                else
                {
                    member.Status = MemberStatus.Active;
                    member.JoinedAtUtc = now;
                    member.EndedAtUtc = null;
                    member.EndedByUserId = null;
                }
            }

            request.Status = BookingRequestStatus.Approved;
            request.DecidedByUserId = actingUserId;
            request.DecidedAtUtc = now;

            await db.SaveChangesAsync();

            return GroupResult.Ok(request.ClassGroupId, T("Request approved."));
        }, r => r.Succeeded);

    // ---------- generation ----------

    internal record DayInput(DayOfWeek Day, TimeOnly Start, TimeOnly End);

    internal record PlannedOccurrence(DateOnly Date, TimeOnly LocalStart, DateTime StartUtc, DateTime EndUtc);

    internal record OccurrencePlan(
        List<PlannedOccurrence> Occurrences,
        int SkippedTimeOff,
        int SkippedMissingHour,
        string? Error = null);

    internal static List<DayInput> Ticked(ClassGroupFormViewModel form) =>
        [.. form.Days
            .Where(d => d.Selected && d.StartTime is not null && d.EndTime is not null)
            .Select(d => new DayInput(d.DayOfWeek, d.StartTime!.Value, d.EndTime!.Value))];

    internal static string? Validate(ClassGroupFormViewModel form, List<DayInput> days)
    {
        if (days.Count == 0)
        {
            return T("Tick at least one day, and give it a start and an end time.");
        }

        if (days.FirstOrDefault(d => d.End <= d.Start) is { } backwards)
        {
            return T("{0} ends before it starts.", backwards.Day);
        }

        if (form.EndDate < form.StartDate)
        {
            return T("The last week cannot end before the first week starts.");
        }

        if (form.EndDate.DayNumber - form.StartDate.DayNumber > MaxDateRangeDays)
        {
            return T("Keep the date range within about a year.");
        }

        return null;
    }

    internal async Task<string?> OutsideWorkingHoursAsync(Guid teacherId, ClassGroupFormViewModel form, List<DayInput> days)
    {
        var windows = await db.TeacherAvailabilities
            .Where(a => a.TeacherId == teacherId
                && a.IsActive
                && a.EffectiveFrom <= form.EndDate
                && (a.EffectiveTo == null || a.EffectiveTo >= form.StartDate))
            .Select(a => new { a.DayOfWeek, a.StartTime, a.EndTime })
            .ToListAsync();

        if (windows.Count == 0)
        {
            return T("You have no working hours yet. Set them under Availability, then create the class.");
        }

        foreach (var day in days)
        {
            var inside = windows.Any(w => w.DayOfWeek == day.Day && w.StartTime <= day.Start && w.EndTime >= day.End);
            if (!inside)
            {
                return T("{0} {1:HH:mm}-{2:HH:mm} is outside your working hours. Widen them under Availability, or move the class.",
                    Ui.DayName(day.Day), day.Start, day.End);
            }
        }

        return null;
    }

    internal async Task<OccurrencePlan> PlanAsync(
        Guid teacherId,
        WallClock clock,
        ClassGroupFormViewModel form,
        List<DayInput> days,
        int? excludeGroupId)
    {
        // Without a repeat, only the seven days from the start date produce meetings.
        var last = form.RepeatsWeekly
            ? form.EndDate
            : Min(form.EndDate, form.StartDate.AddDays(6));

        var timeOff = await db.TeacherTimeOffs
            .Where(o => o.TeacherId == teacherId)
            .Select(o => new { o.StartUtc, o.EndUtc })
            .ToListAsync();

        var planned = new List<PlannedOccurrence>();
        var skippedTimeOff = 0;
        var skippedMissingHour = 0;

        for (var date = form.StartDate; date <= last; date = date.AddDays(1))
        {
            foreach (var day in days.Where(d => d.Day == date.DayOfWeek))
            {
                if (!clock.Exists(date, day.Start) || !clock.Exists(date, day.End))
                {
                    skippedMissingHour++;
                    continue;
                }

                var startUtc = clock.ToUtc(date, day.Start);
                var endUtc = clock.ToUtc(date, day.End);

                if (endUtc <= startUtc)
                {
                    skippedMissingHour++;
                    continue;
                }

                if (timeOff.Any(o => o.StartUtc < endUtc && o.EndUtc > startUtc))
                {
                    skippedTimeOff++;
                    continue;
                }

                planned.Add(new PlannedOccurrence(date, day.Start, startUtc, endUtc));
            }
        }

        var plan = new OccurrencePlan(planned, skippedTimeOff, skippedMissingHour);

        if (planned.Count == 0)
        {
            return plan with { Error = T("That produces no meetings at all. Check the days and the date range.") };
        }

        if (planned.Count > MaxOccurrences)
        {
            return plan with { Error = T("That would create {0} meetings. Shorten the date range.", planned.Count) };
        }

        planned.Sort((a, b) => a.StartUtc.CompareTo(b.StartUtc));

        for (var i = 1; i < planned.Count; i++)
        {
            if (planned[i].StartUtc < planned[i - 1].EndUtc)
            {
                return plan with
                {
                    Error = T("Two of the days you picked overlap on {0:ddd d MMM}.", planned[i].Date)
                };
            }
        }

        if (await FirstClashAsync(teacherId, planned, excludeGroupId) is { } clash)
        {
            return plan with
            {
                Error = T("You already have something booked on {0:ddd d MMM} at {1:HH:mm}. Pick another time.", clash.Date, clash.LocalStart)
            };
        }

        return plan;
    }

    /// <summary>
    /// The unique index on (TeacherId, StartUtc) catches an identical start; a partial
    /// overlap such as 09:00-10:30 against 10:00-11:00 needs this range check.
    /// </summary>
    internal async Task<PlannedOccurrence?> FirstClashAsync(
        Guid teacherId,
        List<PlannedOccurrence> planned,
        int? excludeGroupId)
    {
        var from = planned[0].StartUtc;
        var to = planned.Max(p => p.EndUtc);

        var query = db.TeacherSlots.Where(s => s.TeacherId == teacherId && s.StartUtc < to && s.EndUtc > from);

        if (excludeGroupId is { } groupId)
        {
            query = query.Where(s => s.ClassGroupScheduleId == null
                || s.ClassGroupSchedule!.ClassGroupId != groupId);
        }

        var existing = await query.Select(s => new { s.StartUtc, s.EndUtc }).ToListAsync();

        return planned.FirstOrDefault(p => existing.Any(e => e.StartUtc < p.EndUtc && e.EndUtc > p.StartUtc));
    }

    internal List<ClassGroupSchedule> AddSchedule(int groupId, List<DayInput> days)
    {
        var schedule = days
            .Select(d => new ClassGroupSchedule
            {
                ClassGroupId = groupId,
                DayOfWeek = d.Day,
                StartTime = d.Start,
                EndTime = d.End
            })
            .ToList();

        db.ClassGroupSchedules.AddRange(schedule);

        return schedule;
    }

    internal void Materialise(
        ClassGroup group,
        List<ClassGroupSchedule> schedule,
        List<PlannedOccurrence> planned,
        decimal hourlyRate)
    {
        var rows = schedule.ToDictionary(s => (s.DayOfWeek, s.StartTime));

        foreach (var occurrence in planned)
        {
            var row = rows[(occurrence.Date.DayOfWeek, occurrence.LocalStart)];
            var hours = (decimal)(occurrence.EndUtc - occurrence.StartUtc).TotalHours;

            var slot = new TeacherSlot
            {
                TeacherId = group.TeacherId,
                StartUtc = occurrence.StartUtc,
                EndUtc = occurrence.EndUtc,
                Status = SlotStatus.Booked,
                Origin = SlotOrigin.Generated,
                ClassGroupScheduleId = row.Id
            };

            db.TeacherSlots.Add(slot);

            db.Sessions.Add(new Session
            {
                Slot = slot,
                ClassGroupId = group.Id,
                TeacherId = group.TeacherId,
                SubjectId = group.SubjectId,
                Type = group.MaxStudents == 1 ? SessionType.OneToOne : SessionType.Group,
                Kind = group.Kind,
                Title = group.Title,
                Capacity = group.MaxStudents,
                TargetGradeLevel = group.GradeLevel,
                DefaultPrice = Math.Round(hourlyRate * hours, 2),
                StartUtc = occurrence.StartUtc,
                EndUtc = occurrence.EndUtc,
                IsPublished = true,
                AllowSelfBooking = group.IsOpenForEnrollment
            });
        }
    }

    internal static string Describe(OccurrencePlan plan)
    {
        var parts = new List<string> { T("{0} meetings scheduled.", plan.Occurrences.Count) };

        if (plan.SkippedTimeOff > 0)
        {
            parts.Add(T("{0} skipped for time off.", plan.SkippedTimeOff));
        }

        if (plan.SkippedMissingHour > 0)
        {
            parts.Add(T("{0} skipped: that hour does not exist on the day the clocks change.", plan.SkippedMissingHour));
        }

        return string.Join(" ", parts);
    }

    // ---------- small helpers ----------

    internal record TeacherContext(WallClock Clock, decimal HourlyRate, bool TeachesSubject);

    /// <remarks>
    /// A deactivated subject counts as not taught, except <paramref name="currentSubjectId"/>:
    /// a class already on it can still be edited.
    /// </remarks>
    internal async Task<TeacherContext?> LoadTeacherAsync(Guid teacherId, int subjectId, int? currentSubjectId = null)
    {
        var row = await db.Teachers
            .Where(t => t.UserId == teacherId)
            .Select(t => new
            {
                t.User.TimeZoneId,
                t.HourlyRate,

                // One row when the teacher is assigned this subject, holding its rate
                // override if it has one, so a single query answers both questions.
                Assignment = t.Subjects
                    .Where(s => s.SubjectId == subjectId && (s.Subject.IsActive || s.SubjectId == currentSubjectId))
                    .Select(s => s.HourlyRateOverride)
                    .ToList()
            })
            .FirstOrDefaultAsync();

        if (row is null)
        {
            return null;
        }

        return new TeacherContext(
            new WallClock(row.TimeZoneId),
            row.Assignment.FirstOrDefault() ?? row.HourlyRate,
            row.Assignment.Count > 0);
    }

    internal Task<WallClock> ClockAsync(Guid teacherId) => db.TeacherClockAsync(teacherId);

    internal Task<string?> SubjectLineAsync(Guid teacherId) => db.TeacherSubjectLineAsync(teacherId);

    internal async Task<bool> ScheduleChangedAsync(ClassGroup group, ClassGroupFormViewModel form, List<DayInput> days)
    {
        if (group.SubjectId != form.SubjectId
            || group.GradeLevel != form.GradeLevel
            || group.Kind != form.Kind
            || group.StartDate != form.StartDate
            || group.EndDate != form.EndDate
            || group.RepeatsWeekly != form.RepeatsWeekly)
        {
            return true;
        }

        var current = await db.ClassGroupSchedules
            .Where(s => s.ClassGroupId == group.Id)
            .Select(s => new { s.DayOfWeek, s.StartTime, s.EndTime })
            .ToListAsync();

        return current.Count != days.Count
            || days.Any(d => !current.Any(c => c.DayOfWeek == d.Day && c.StartTime == d.Start && c.EndTime == d.End));
    }

    internal static void ApplyOpenFields(ClassGroup group, ClassGroupFormViewModel form)
    {
        group.Title = Clean(form.Title);
        group.MaxStudents = form.MaxStudents;
        group.IsOpenForEnrollment = form.IsOpenForEnrollment;
    }

    internal static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;

    internal static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
