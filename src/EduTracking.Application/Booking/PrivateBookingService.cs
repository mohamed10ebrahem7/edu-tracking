using EduTracking.Application.Teaching;
using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Booking;

/// <summary>
/// Private sessions: a student (or a parent for their children) picks one of a teacher's free
/// slots. Free slots are taken from the teacher's own week grid, so the student sees exactly the
/// availability the teacher sees. The price is the teacher's hourly rate per student.
/// </summary>
public class PrivateBookingService(IApplicationDbContext db, TeacherScheduleService schedule)
{
    /// <summary>How far ahead free slots are offered.</summary>
    public const int WeeksAhead = 4;

    /// <summary>Active teachers who take bookings and have set working hours.</summary>
    public async Task<IReadOnlyList<BookableTeacher>> ListTeachersAsync(WallClock viewer, int? subjectId)
    {
        var query = db.Teachers.Where(t => t.User.IsActive && t.IsAcceptingBookings && t.WeeklyAvailability.Any(a => a.IsActive));
        if (subjectId is { } subject)
        {
            query = query.Where(t => t.Subjects.Any(s => s.SubjectId == subject));
        }

        var teachers = await query
            .AsNoTracking()
            .OrderBy(t => t.User.FullName)
            .Select(t => new
            {
                t.UserId,
                t.User.FullName,
                t.Bio,
                Subjects = t.Subjects.OrderBy(s => s.Subject.Name).Select(s => s.Subject.Name).ToList(),
                t.HourlyRate,
                t.MinBookingNoticeHours,
                t.AutoApproveBookings
            })
            .ToListAsync();

        var result = new List<BookableTeacher>();
        foreach (var t in teachers)
        {
            var next = await NextFreeAsync(t.UserId, t.MinBookingNoticeHours, t.HourlyRate);
            result.Add(new BookableTeacher(t.UserId, t.FullName, t.Bio, t.Subjects, t.HourlyRate, t.MinBookingNoticeHours,
                t.AutoApproveBookings, next is null ? null : Local(viewer, next.StartUtc)));
        }

        return result;
    }

    public async Task<IReadOnlyList<SubjectOption>> SubjectsAsync() =>
        await db.Subjects.OrderBy(s => s.Name).Select(s => new SubjectOption(s.Id, s.Name)).ToListAsync();

    /// <summary>Null when the teacher does not exist, is inactive, or is not taking bookings.</summary>
    public async Task<TeacherSlotsView?> GetSlotsAsync(Guid teacherId, WallClock viewer, DateOnly? week)
    {
        var teacher = await db.Teachers
            .AsNoTracking()
            .Where(t => t.UserId == teacherId && t.User.IsActive && t.IsAcceptingBookings)
            .Select(t => new
            {
                t.UserId, t.User.FullName, t.Bio, t.HourlyRate, t.MinBookingNoticeHours, t.AutoApproveBookings,
                Subjects = t.Subjects.OrderBy(s => s.Subject.Name).Select(s => new SubjectOption(s.SubjectId, s.Subject.Name)).ToList()
            })
            .FirstOrDefaultAsync();

        if (teacher is null)
        {
            return null;
        }

        var today = viewer.Today();
        var thisWeek = Monday(today);
        var weekStart = Monday(week ?? today);
        if (weekStart < thisWeek)
        {
            weekStart = thisWeek;
        }
        if (weekStart > thisWeek.AddDays(7 * (WeeksAhead - 1)))
        {
            weekStart = thisWeek.AddDays(7 * (WeeksAhead - 1));
        }

        var fromUtc = viewer.StartOfDayUtc(weekStart);
        var toUtc = viewer.StartOfDayUtc(weekStart.AddDays(7));
        var slots = (await FreeSlotsAsync(teacherId, fromUtc, toUtc, teacher.MinBookingNoticeHours, teacher.HourlyRate))
            .Select(s => Present(viewer, s))
            .ToList();

        var next = slots.Count > 0 ? null : await NextFreeAsync(teacherId, teacher.MinBookingNoticeHours, teacher.HourlyRate);

        return new TeacherSlotsView
        {
            Teacher = new BookableTeacher(teacher.UserId, teacher.FullName, teacher.Bio, [.. teacher.Subjects.Select(s => s.Name)],
                teacher.HourlyRate, teacher.MinBookingNoticeHours, teacher.AutoApproveBookings,
                next is null ? slots.FirstOrDefault() is { } first ? first.Date.ToDateTime(first.Start) : null : Local(viewer, next.StartUtc)),
            SubjectChoices = teacher.Subjects,
            ZoneName = viewer.ZoneName,
            WeekStart = weekStart,
            ThisWeekStart = thisWeek,
            Days = [.. Enumerable.Range(0, 7)
                .Select(i => weekStart.AddDays(i))
                .Select(d => new FreeDay(d, [.. slots.Where(s => s.Date == d).OrderBy(s => s.Start)]))]
        };
    }

    // ---------- free slots ----------

    internal record RawSlot(DateTime StartUtc, DateTime EndUtc, decimal PricePerStudent);

    /// <summary>
    /// Free slots of the teacher's own week grid that start in [fromUtc, toUtc), are still beyond
    /// the teacher's notice period, and fall within the booking horizon.
    /// </summary>
    internal async Task<List<RawSlot>> FreeSlotsAsync(Guid teacherId, DateTime fromUtc, DateTime toUtc, int noticeHours, decimal rate)
    {
        var teacherClock = await db.TeacherClockAsync(teacherId);
        var earliest = DateTime.UtcNow.AddHours(noticeHours);
        var horizon = DateTime.UtcNow.AddDays(7 * WeeksAhead);
        var result = new List<RawSlot>();

        // The window may straddle two of the teacher's weeks.
        var (firstDay, _) = teacherClock.ToLocal(fromUtc);
        var (lastDay, _) = teacherClock.ToLocal(toUtc);
        for (var week = Monday(firstDay); week <= lastDay; week = week.AddDays(7))
        {
            var grid = await schedule.GetWeekAsync(teacherId, week, "");
            foreach (var cell in grid.Rows.SelectMany(r => r.Cells).OfType<ScheduleCell>().Where(c => c.State == CellKind.Free))
            {
                if (!teacherClock.Exists(cell.Date, cell.Start))
                {
                    continue;
                }

                var start = teacherClock.ToUtc(cell.Date, cell.Start);
                var end = cell.End <= cell.Start ? start.AddHours(1) : teacherClock.ToUtc(cell.Date, cell.End);
                if (start >= fromUtc && start < toUtc && start >= earliest && start < horizon && end > start)
                {
                    result.Add(new RawSlot(start, end, Price(rate, start, end)));
                }
            }
        }

        return [.. result.DistinctBy(s => s.StartUtc).OrderBy(s => s.StartUtc)];
    }

    internal static decimal Price(decimal hourlyRate, DateTime startUtc, DateTime endUtc) =>
        Math.Round(hourlyRate * (decimal)(endUtc - startUtc).TotalHours, 2);

    private async Task<RawSlot?> NextFreeAsync(Guid teacherId, int noticeHours, decimal rate)
    {
        var now = DateTime.UtcNow;
        for (var w = 0; w < WeeksAhead; w++)
        {
            var slots = await FreeSlotsAsync(teacherId, now.AddDays(7 * w), now.AddDays(7 * (w + 1)), noticeHours, rate);
            if (slots.Count > 0)
            {
                return slots[0];
            }
        }

        return null;
    }

    private static FreeSlot Present(WallClock viewer, RawSlot s)
    {
        var (date, start) = viewer.ToLocal(s.StartUtc);
        var (_, end) = viewer.ToLocal(s.EndUtc);
        return new FreeSlot(s.StartUtc, s.EndUtc, date, start, end, s.PricePerStudent);
    }

    private static DateTime Local(WallClock clock, DateTime utc)
    {
        var (date, time) = clock.ToLocal(utc);
        return date.ToDateTime(time);
    }

    private static DateOnly Monday(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
}
