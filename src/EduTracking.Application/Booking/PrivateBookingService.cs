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
public class PrivateBookingService(IApplicationDbContext db, TeacherScheduleService schedule, ClassGroupService groups)
{
    public const int MaxMessageLength = 1000;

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
                Subjects = t.Subjects.Where(s => s.Subject.IsActive).OrderBy(s => IsArabic ? s.Subject.NameAr ?? s.Subject.Name : s.Subject.Name).Select(s => IsArabic ? s.Subject.NameAr ?? s.Subject.Name : s.Subject.Name).ToList(),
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
        await db.Subjects.Where(s => s.IsActive).OrderBy(s => IsArabic ? s.NameAr ?? s.Name : s.Name).Select(s => new SubjectOption(s.Id, IsArabic ? s.NameAr ?? s.Name : s.Name)).ToListAsync();

    /// <summary>Null when the teacher does not exist, is inactive, or is not taking bookings.</summary>
    public async Task<TeacherSlotsView?> GetSlotsAsync(Guid teacherId, WallClock viewer, DateOnly? week)
    {
        var teacher = await db.Teachers
            .AsNoTracking()
            .Where(t => t.UserId == teacherId && t.User.IsActive && t.IsAcceptingBookings)
            .Select(t => new
            {
                t.UserId, t.User.FullName, t.Bio, t.HourlyRate, t.MinBookingNoticeHours, t.AutoApproveBookings,
                Subjects = t.Subjects.Where(s => s.Subject.IsActive).OrderBy(s => IsArabic ? s.Subject.NameAr ?? s.Subject.Name : s.Subject.Name).Select(s => new SubjectOption(s.SubjectId, IsArabic ? s.Subject.NameAr ?? s.Subject.Name : s.Subject.Name)).ToList()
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

    // ---------- booking ----------

    /// <summary>The confirmation step; null when the slot is not (or no longer) free.</summary>
    public async Task<BookingFormView?> GetBookingFormAsync(Guid teacherId, DateTime startUtc, WallClock viewer)
    {
        var view = await GetSlotsAsync(teacherId, viewer, viewer.ToLocal(startUtc).Date);
        var slot = view?.Days.SelectMany(d => d.Slots).FirstOrDefault(s => s.StartUtc == startUtc);
        return view is null || slot is null
            ? null
            : new BookingFormView { Teacher = view.Teacher, Slot = slot, Subjects = view.SubjectChoices, ZoneName = view.ZoneName };
    }

    /// <summary>
    /// Books a free slot as a private session for the given students. The session is created
    /// through the teacher's own <see cref="ClassGroupService.CreateAsync"/>, which checks working
    /// hours, overlaps and time off again, and the slot's unique index stops two people taking the
    /// same time. Each student gets a join request; teachers who auto-approve confirm at once.
    /// </summary>
    public async Task<BookingResult> BookAsync(BookingCommand command)
    {
        var teacher = await db.Teachers
            .Where(t => t.UserId == command.TeacherId && t.User.IsActive && t.IsAcceptingBookings)
            .Select(t => new
            {
                t.HourlyRate, t.MinBookingNoticeHours, t.AutoApproveBookings,
                Subjects = t.Subjects.Where(s => s.Subject.IsActive).Select(s => new { s.SubjectId, Name = IsArabic ? s.Subject.NameAr ?? s.Subject.Name : s.Subject.Name }).ToList()
            })
            .FirstOrDefaultAsync();

        if (teacher is null)
        {
            return BookingResult.Fail(T("This teacher is not taking bookings right now."));
        }

        var subject = teacher.Subjects.FirstOrDefault(s => s.SubjectId == command.SubjectId);
        if (subject is null)
        {
            return BookingResult.Fail(T("Pick one of the teacher's subjects."));
        }

        var studentIds = command.StudentIds.Distinct().ToList();
        if (studentIds.Count == 0)
        {
            return BookingResult.Fail(T("Choose who the session is for."));
        }

        if (studentIds.Count > ClassGroup.MaxAllowedStudents)
        {
            return BookingResult.Fail(T("A private session can have at most {0} students.", ClassGroup.MaxAllowedStudents));
        }

        var message = string.IsNullOrWhiteSpace(command.Message) ? null : command.Message.Trim();
        if (message?.Length > MaxMessageLength)
        {
            return BookingResult.Fail(T("Keep the message to {0} characters.", MaxMessageLength));
        }

        var students = await db.Students
            .Where(s => studentIds.Contains(s.UserId) && s.User.IsActive)
            .Select(s => new { s.UserId, s.GradeLevel })
            .ToListAsync();
        if (students.Count != studentIds.Count)
        {
            return BookingResult.Fail(T("One of the students could not be found."));
        }

        // Friends invited by username: they must be other active students, and they only get a
        // place once they accept.
        var inviteNames = command.InviteUserNames
            .Select(n => n.Trim())
            .Where(n => n.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (inviteNames.Count > BookingFormView.MaxInvites)
        {
            return BookingResult.Fail(T("Invite at most {0} friends.", BookingFormView.MaxInvites));
        }

        var invited = new List<Guid>();
        foreach (var name in inviteNames)
        {
            var normalised = name.ToUpperInvariant();
            var friend = await db.Students
                .Where(s => s.User.NormalizedUserName == normalised && s.User.IsActive)
                .Select(s => (Guid?)s.UserId)
                .FirstOrDefaultAsync();
            if (friend is not { } id)
            {
                return BookingResult.Fail(T("No student uses the username \"{0}\". Check it with your friend.", name));
            }

            if (studentIds.Contains(id))
            {
                return BookingResult.Fail(T("You are already in the session; invite other students."));
            }

            invited.Add(id);
        }

        if (studentIds.Count + invited.Count > ClassGroup.MaxAllowedStudents)
        {
            return BookingResult.Fail(T("A private session can have at most {0} students.", ClassGroup.MaxAllowedStudents));
        }

        var slot = (await FreeSlotsAsync(command.TeacherId, command.StartUtc, command.StartUtc.AddMinutes(1),
                teacher.MinBookingNoticeHours, teacher.HourlyRate))
            .FirstOrDefault(s => s.StartUtc == command.StartUtc);
        if (slot is null)
        {
            return BookingResult.Fail(T("That time is no longer free. Pick another one."));
        }

        var teacherClock = await db.TeacherClockAsync(command.TeacherId);
        var (date, start) = teacherClock.ToLocal(slot.StartUtc);
        var (_, end) = teacherClock.ToLocal(slot.EndUtc);

        var form = new ClassGroupFormViewModel
        {
            SubjectId = subject.SubjectId,
            GradeLevel = students.First(s => s.UserId == studentIds[0]).GradeLevel,
            Kind = ClassKind.Lecture,
            Title = T("Private {0}", subject.Name),
            MaxStudents = studentIds.Count + invited.Count,
            StartDate = date,
            EndDate = date,
            RepeatsWeekly = false,
            IsOpenForEnrollment = false,
            Days = ClassGroupFormViewModel.EmptyWeek()
        };
        var row = form.Days.Single(d => d.DayOfWeek == date.DayOfWeek);
        row.Selected = true;
        row.StartTime = start;
        row.EndTime = end;

        GroupResult created;
        try
        {
            created = await groups.CreateAsync(command.TeacherId, form);
        }
        catch (DbUpdateException)
        {
            return BookingResult.Fail(T("Someone booked that time a moment ago. Pick another one."));
        }

        if (!created.Succeeded)
        {
            return BookingResult.Fail(created.Error!);
        }

        var group = await db.ClassGroups.FirstAsync(g => g.Id == created.GroupId);
        group.IsPrivate = true;
        var now = DateTime.UtcNow;
        var requests = studentIds.Select(id => new BookingRequest
        {
            ClassGroupId = group.Id,
            TeacherId = command.TeacherId,
            StudentId = id,
            RequestedByUserId = command.ActingUserId,
            RequestedAtUtc = now,
            StudentMessage = message,
            Status = BookingRequestStatus.Pending
        }).ToList();
        db.BookingRequests.AddRange(requests);
        db.BookingRequests.AddRange(invited.Select(id => new BookingRequest
        {
            ClassGroupId = group.Id,
            TeacherId = command.TeacherId,
            StudentId = id,
            RequestedByUserId = command.ActingUserId,
            RequestedAtUtc = now,
            StudentMessage = message,
            Status = BookingRequestStatus.Invited
        }));
        await db.SaveChangesAsync();

        var total = slot.PricePerStudent * (studentIds.Count + invited.Count);
        var whereToLook = studentIds.Contains(command.ActingUserId) ? T("under My Classes") : T("on each child's Classes page");
        var invitedNote = invited.Count switch
        {
            0 => "",
            1 => " " + T("Your friend has been invited and joins once they accept."),
            _ => " " + T("Your friends have been invited and join once they accept.")
        };
        if (!teacher.AutoApproveBookings)
        {
            return new BookingResult(true, null, group.Id,
                T("Booked. The teacher confirms it soon; you will see the answer {0}.", whereToLook) + invitedNote, total);
        }

        foreach (var request in requests)
        {
            await groups.ApproveRequestAsync(command.TeacherId, request.Id, command.TeacherId);
        }

        return new BookingResult(true, null, group.Id, T("Booked and confirmed. It is on the schedule.") + invitedNote, total);
    }

    /// <summary>
    /// A parent books one session for some of their own children: each child takes a place
    /// and the parent pays the per-student price for each. Children need not accept, and only
    /// children linked to this parent can be booked.
    /// </summary>
    public async Task<BookingResult> BookForChildrenAsync(Guid parentId, Guid teacherId, DateTime startUtc, int subjectId,
        IReadOnlyList<Guid> childIds, string? message)
    {
        var chosen = childIds.Distinct().ToList();
        if (chosen.Count == 0)
        {
            return BookingResult.Fail(T("Choose at least one child."));
        }

        var linked = await db.Parents
            .Where(p => p.UserId == parentId && p.User.IsActive)
            .SelectMany(p => p.Children)
            .Where(c => c.Student.User.IsActive)
            .Select(c => c.StudentId)
            .ToListAsync();
        if (chosen.Any(id => !linked.Contains(id)))
        {
            return BookingResult.Fail(T("You can only book for your own children."));
        }

        return await BookAsync(new BookingCommand(teacherId, startUtc, subjectId, chosen, parentId, message));
    }

    // ---------- invitations ----------

    /// <summary>The invited student agrees: their place goes to the teacher (or is confirmed straight away).</summary>
    public async Task<GroupResult> AcceptInvitationAsync(Guid studentId, long requestId)
    {
        var request = await db.BookingRequests
            .Include(r => r.ClassGroup).ThenInclude(g => g.Teacher)
            .FirstOrDefaultAsync(r => r.Id == requestId && r.StudentId == studentId);

        if (request is null || request.Status != BookingRequestStatus.Invited)
        {
            return GroupResult.Fail(T("That invitation is no longer open."));
        }

        var now = DateTime.UtcNow;
        if (!await db.Sessions.AnyAsync(s => s.ClassGroupId == request.ClassGroupId && s.StartUtc > now))
        {
            return GroupResult.Fail(T("That session has already started or was cancelled."));
        }

        request.Status = BookingRequestStatus.Pending;
        request.RequestedAtUtc = now;
        await db.SaveChangesAsync();

        if (!request.ClassGroup.Teacher.AutoApproveBookings)
        {
            return GroupResult.Ok(request.ClassGroupId, T("Accepted. The teacher confirms your place soon."));
        }

        var approved = await groups.ApproveRequestAsync(request.TeacherId, request.Id, request.TeacherId);
        return approved.Succeeded
            ? GroupResult.Ok(request.ClassGroupId, T("Accepted. You are in the session."))
            : GroupResult.Ok(request.ClassGroupId, T("Accepted. The teacher confirms your place soon."));
    }

    /// <summary>The invited student says no; if nobody is left in the session, the slot is freed.</summary>
    public async Task<GroupResult> DeclineInvitationAsync(Guid studentId, long requestId)
    {
        var request = await db.BookingRequests.FirstOrDefaultAsync(r => r.Id == requestId && r.StudentId == studentId);
        if (request is null || request.Status != BookingRequestStatus.Invited)
        {
            return GroupResult.Fail(T("That invitation is no longer open."));
        }

        request.Status = BookingRequestStatus.WithdrawnByStudent;
        request.DecidedByUserId = studentId;
        request.DecidedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await db.ReleaseIfEmptyAsync(request.ClassGroupId);

        return GroupResult.Ok(request.ClassGroupId, T("Invitation declined."));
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
