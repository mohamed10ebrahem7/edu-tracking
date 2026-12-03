using EduTracking.Application.Teaching;
using EduTracking.Domain;
using EduTracking.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Students;

/// <summary>
/// The student's side of class membership: finding a class and asking to join it. The
/// teacher's side (approve, decline, remove) stays in <see cref="ClassGroupService"/>, and
/// auto-approval goes through that same code so places are only ever claimed one way.
/// </summary>
public class StudentClassService(
    IApplicationDbContext db,
    StudentPortalService portal,
    ClassGroupService groups,
    AccountAdminService accounts)
{
    public const int MaxMessageLength = 1000;

    // ---------- finding a class ----------

    public async Task<ClassCatalogViewModel?> GetCatalogAsync(Guid studentId, ClassCatalogFilter filter)
    {
        if (await portal.GetHeaderAsync(studentId) is not { } student)
        {
            return null;
        }

        var clock = new WallClock(student.TimeZoneId);
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);

        var query = JoinableClasses(student.GradeLevel, today);

        if (filter.SubjectId is { } subjectId)
        {
            query = query.Where(g => g.SubjectId == subjectId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(g => (g.Title != null && g.Title.Contains(term))
                || g.Subject.Name.Contains(term) || (g.Subject.NameAr != null && g.Subject.NameAr.Contains(term))
                || g.Teacher.User.SearchName.Contains(SearchText.Normalize(term)));
        }

        var classes = await query
            .AsNoTracking()
            .OrderBy(g => IsArabic ? g.Subject.NameAr ?? g.Subject.Name : g.Subject.Name).ThenBy(g => g.StartDate)
            .Select(g => new
            {
                g.Id,
                g.Title,
                Subject = IsArabic ? g.Subject.NameAr ?? g.Subject.Name : g.Subject.Name,
                Teacher = g.Teacher.User.FullName,
                g.Kind,
                g.MembersCount,
                g.MaxStudents,
                g.EndDate,
                g.IsOpenForEnrollment,
                g.Teacher.IsAcceptingBookings,
                Meetings = g.Sessions
                    .Where(s => s.StartUtc > now && s.Status == SessionStatus.Scheduled)
                    .OrderBy(s => s.StartUtc)
                    .Select(s => new { s.StartUtc, s.EndUtc })
                    .ToList(),
                IsMember = g.Members.Any(m => m.StudentId == studentId && m.Status == MemberStatus.Active),
                IsPending = g.JoinRequests.Any(r => r.StudentId == studentId && r.Status == BookingRequestStatus.Pending)
            })
            .ToListAsync();

        var subjects = await JoinableClasses(student.GradeLevel, today)
            .Select(g => new { g.Subject.Id, Name = IsArabic ? g.Subject.NameAr ?? (IsArabic ? g.Subject.NameAr ?? g.Subject.Name : g.Subject.Name) : (IsArabic ? g.Subject.NameAr ?? g.Subject.Name : g.Subject.Name) })
            .Distinct()
            .OrderBy(s => s.Name)
            .ToListAsync();

        return student.Apply(new ClassCatalogViewModel
        {
            Filter = filter,
            GradeLevel = student.GradeLevel,
            ZoneName = clock.ZoneName,
            Subjects = [.. subjects.Select(s => new CatalogSubject(s.Id, s.Name))],
            Classes = [.. classes
                .Where(c => c.Meetings.Count > 0 || c.IsMember)
                .Select(c => new CatalogClassRow(
                    c.Id,
                    string.IsNullOrWhiteSpace(c.Title) ? c.Subject : c.Title,
                    c.Subject,
                    c.Teacher,
                    c.Kind,
                    WeeklyPattern(clock, c.Meetings.Select(m => (m.StartUtc, m.EndUtc))),
                    c.Meetings.Count > 0 ? Local(clock, c.Meetings[0].StartUtc) : null,
                    c.Meetings.Count,
                    c.MembersCount,
                    c.MaxStudents,
                    c.EndDate,
                    StateOf(c.IsMember, c.IsPending, c.IsOpenForEnrollment && c.IsAcceptingBookings,
                        c.MembersCount >= c.MaxStudents)))]
        });
    }

    public async Task<ClassDetailViewModel?> GetClassAsync(Guid studentId, int groupId)
    {
        if (await portal.GetHeaderAsync(studentId) is not { } student)
        {
            return null;
        }

        var check = await CheckAsync(studentId, student.GradeLevel, groupId);
        if (check is null)
        {
            return null;
        }

        var clock = new WallClock(student.TimeZoneId);
        var c = check.Class;

        return student.Apply(new ClassDetailViewModel
        {
            Id = c.Id,
            Name = string.IsNullOrWhiteSpace(c.Title) ? c.Subject : c.Title,
            Subject = c.Subject,
            Teacher = c.Teacher,
            TeacherBio = c.TeacherBio,
            GradeLevel = c.GradeLevel,
            Kind = c.Kind,
            StartDate = c.StartDate,
            EndDate = c.EndDate,
            Members = c.MembersCount,
            MaxStudents = c.MaxStudents,
            AutoApprove = c.AutoApproveBookings,
            ZoneName = clock.ZoneName,
            WeeklyPattern = WeeklyPattern(clock, c.Meetings),
            UpcomingMeetings = [.. c.Meetings.Take(12).Select(m =>
            {
                var (date, start) = clock.ToLocal(m.StartUtc);
                var (_, end) = clock.ToLocal(m.EndUtc);
                return new MeetingRow(date, start, end);
            })],
            State = check.State,
            BlockedReason = check.BlockedReason
        });
    }

    // ---------- asking to join ----------

    /// <summary>
    /// Records a join request. A pending request does not hold a place; the teacher decides.
    /// When the teacher auto-approves, the request is approved straight away through
    /// <see cref="ClassGroupService.ApproveRequestAsync"/>.
    /// </summary>
    /// <param name="actingUserId">The student, or later a parent acting for them.</param>
    public async Task<GroupResult> RequestToJoinAsync(Guid studentId, int groupId, string? message, Guid actingUserId)
    {
        if (await portal.GetHeaderAsync(studentId) is not { } student)
        {
            return GroupResult.Fail(T("Your student profile could not be found."));
        }

        var text = string.IsNullOrWhiteSpace(message) ? null : message.Trim();
        if (text?.Length > MaxMessageLength)
        {
            return GroupResult.Fail(T("Keep the message to {0} characters.", MaxMessageLength));
        }

        var check = await CheckAsync(studentId, student.GradeLevel, groupId);
        if (check is null)
        {
            return GroupResult.Fail(T("That class is not available."));
        }

        if (check.BlockedReason is { } reason)
        {
            return GroupResult.Fail(reason);
        }

        var request = new BookingRequest
        {
            ClassGroupId = groupId,
            TeacherId = check.Class.TeacherId,
            StudentId = studentId,
            RequestedByUserId = actingUserId,
            RequestedAtUtc = DateTime.UtcNow,
            StudentMessage = text,
            Status = BookingRequestStatus.Pending
        };

        db.BookingRequests.Add(request);
        await db.SaveChangesAsync();

        if (!check.Class.AutoApproveBookings)
        {
            return GroupResult.Ok(groupId, T("Request sent. You will see the teacher's answer under My Classes."));
        }

        var approved = await groups.ApproveRequestAsync(check.Class.TeacherId, request.Id, check.Class.TeacherId);
        return approved.Succeeded
            ? GroupResult.Ok(groupId, T("You have joined the class."))
            : GroupResult.Ok(groupId, T("Request sent. The class filled up just now, so the teacher will decide."));
    }

    // ---------- my classes and requests ----------

    public async Task<MyClassesViewModel?> GetMyClassesAsync(Guid studentId)
    {
        if (await portal.GetHeaderAsync(studentId) is not { } student)
        {
            return null;
        }

        var clock = new WallClock(student.TimeZoneId);
        var now = DateTime.UtcNow;
        var today = clock.Today();

        var memberships = await db.ClassGroupMembers
            .AsNoTracking()
            .Where(m => m.StudentId == studentId)
            .Select(m => new
            {
                m.ClassGroupId,
                m.ClassGroup.Title,
                Subject = IsArabic ? m.ClassGroup.Subject.NameAr ?? m.ClassGroup.Subject.Name : m.ClassGroup.Subject.Name,
                Teacher = m.ClassGroup.Teacher.User.FullName,
                m.ClassGroup.Kind,
                m.ClassGroup.EndDate,
                m.JoinedAtUtc,
                m.Status,
                m.EndedAtUtc,
                Meetings = m.ClassGroup.Sessions
                    .Where(s => s.StartUtc > now && s.Status == SessionStatus.Scheduled)
                    .OrderBy(s => s.StartUtc)
                    .Select(s => new { s.StartUtc, s.EndUtc })
                    .ToList()
            })
            .ToListAsync();

        var rows = memberships
            .Select(m => new MyClassRow(
                m.ClassGroupId,
                string.IsNullOrWhiteSpace(m.Title) ? m.Subject : m.Title,
                m.Subject,
                m.Teacher,
                m.Kind,
                WeeklyPattern(clock, m.Meetings.Select(x => (x.StartUtc, x.EndUtc))),
                m.Meetings.Count > 0 ? Local(clock, m.Meetings[0].StartUtc) : null,
                m.Meetings.Count,
                m.EndDate,
                m.JoinedAtUtc,
                m.Status,
                m.EndedAtUtc))
            .ToList();

        bool IsCurrent(MyClassRow r) => r.Status == MemberStatus.Active && (r.EndDate >= today || r.MeetingsLeft > 0);

        var invitations = await db.BookingRequests
            .AsNoTracking()
            .Where(r => r.StudentId == studentId && r.Status == BookingRequestStatus.Invited)
            .OrderBy(r => r.RequestedAtUtc)
            .Select(r => new
            {
                r.Id,
                r.ClassGroupId,
                Name = r.ClassGroup.Title ?? (IsArabic ? r.ClassGroup.Subject.NameAr ?? r.ClassGroup.Subject.Name : r.ClassGroup.Subject.Name),
                Teacher = r.Teacher.User.FullName,
                InvitedBy = db.Users.Where(u => u.Id == r.RequestedByUserId).Select(u => u.FullName).FirstOrDefault() ?? "",
                Session = r.ClassGroup.Sessions.OrderBy(s => s.StartUtc).Select(s => new { s.StartUtc, s.EndUtc, s.DefaultPrice }).FirstOrDefault(),
                r.StudentMessage
            })
            .ToListAsync();

        var requests = await db.BookingRequests
            .AsNoTracking()
            .Where(r => r.StudentId == studentId && r.Status != BookingRequestStatus.Invited)
            .OrderByDescending(r => r.RequestedAtUtc)
            .Select(r => new MyRequestRow(
                r.Id,
                r.ClassGroupId,
                r.ClassGroup.Title ?? (IsArabic ? r.ClassGroup.Subject.NameAr ?? r.ClassGroup.Subject.Name : r.ClassGroup.Subject.Name),
                r.Teacher.User.FullName,
                r.RequestedAtUtc,
                r.StudentMessage,
                r.Status,
                r.DecidedAtUtc,
                r.DeclineMessageToStudent)
            {
                RequestedByUserId = r.RequestedByUserId
            })
            .ToListAsync();

        return student.Apply(new MyClassesViewModel
        {
            ZoneName = clock.ZoneName,
            Current = [.. rows.Where(IsCurrent).OrderBy(r => r.NextMeetingLocal ?? DateTime.MaxValue)],
            Past = [.. rows.Where(r => !IsCurrent(r)).OrderByDescending(r => r.EndedAtUtc ?? r.EndDate.ToDateTime(TimeOnly.MinValue))],
            Requests = requests,
            Invitations = [.. invitations
                .Where(i => i.Session is not null && i.Session.StartUtc > now)
                .Select(i => new InvitationRow(i.Id, i.ClassGroupId, i.Name, i.Teacher, i.InvitedBy,
                    Local(clock, i.Session!.StartUtc), (int)(i.Session.EndUtc - i.Session.StartUtc).TotalMinutes,
                    i.Session.DefaultPrice, i.StudentMessage))]
        });
    }

    /// <summary>Takes back a request the teacher has not answered yet.</summary>
    public async Task<GroupResult> WithdrawRequestAsync(Guid studentId, long requestId, Guid actingUserId)
    {
        var request = await db.BookingRequests.FirstOrDefaultAsync(r => r.Id == requestId && r.StudentId == studentId);
        if (request is null)
        {
            return GroupResult.Fail(T("That request no longer exists."));
        }

        if (request.Status != BookingRequestStatus.Pending)
        {
            return GroupResult.Fail(T("The teacher has already answered that request."));
        }

        request.Status = BookingRequestStatus.WithdrawnByStudent;
        request.DecidedByUserId = actingUserId;
        request.DecidedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await db.ReleaseIfEmptyAsync(request.ClassGroupId);

        return GroupResult.Ok(request.ClassGroupId, T("Request withdrawn."));
    }

    /// <summary>
    /// Leaves a class and gives the place back. The membership row is kept (as Left) so the
    /// attendance already recorded against past meetings still makes sense.
    /// </summary>
    public Task<GroupResult> LeaveClassAsync(Guid studentId, int groupId, Guid actingUserId) =>
        accounts.InTransactionAsync(async () =>
        {
            var member = await db.ClassGroupMembers
                .FirstOrDefaultAsync(m => m.ClassGroupId == groupId && m.StudentId == studentId);

            if (member is null || member.Status != MemberStatus.Active)
            {
                return GroupResult.Fail(T("You are not in that class."));
            }

            member.Status = MemberStatus.Left;
            member.EndedAtUtc = DateTime.UtcNow;
            member.EndedByUserId = actingUserId;

            await db.SaveChangesAsync();
            await db.ReleasePlaceAsync(groupId);
            await db.ReleaseIfEmptyAsync(groupId);

            return GroupResult.Ok(groupId, T("You have left the class."));
        }, r => r.Succeeded);

    // ---------- rules ----------

    /// <summary>Open classes for a grade that have not ended and whose teacher is active.</summary>
    private IQueryable<ClassGroup> JoinableClasses(GradeLevel grade, DateOnly today) =>
        db.ClassGroups.Where(g => g.GradeLevel == grade
            && !g.IsPrivate
            && g.EndDate >= today
            && g.Teacher.User.IsActive);

    private record ClassFacts(
        int Id,
        Guid TeacherId,
        string? Title,
        string Subject,
        string Teacher,
        string? TeacherBio,
        GradeLevel GradeLevel,
        ClassKind Kind,
        DateOnly StartDate,
        DateOnly EndDate,
        int MembersCount,
        int MaxStudents,
        bool IsOpenForEnrollment,
        bool IsAcceptingBookings,
        bool AutoApproveBookings,
        int MinBookingNoticeHours,
        bool TeacherActive,
        List<(DateTime StartUtc, DateTime EndUtc)> Meetings);

    private record JoinCheck(ClassFacts Class, JoinState State, string? BlockedReason);

    /// <summary>
    /// Every rule a request must pass, in one place, so the detail page and the request
    /// itself can never disagree. Null when the class does not exist or is not for this grade.
    /// </summary>
    private async Task<JoinCheck?> CheckAsync(Guid studentId, GradeLevel grade, int groupId)
    {
        var now = DateTime.UtcNow;

        var row = await db.ClassGroups
            .AsNoTracking()
            .Where(g => g.Id == groupId && (g.IsPrivate
                ? g.Members.Any(m => m.StudentId == studentId) || g.JoinRequests.Any(r => r.StudentId == studentId)
                : g.GradeLevel == grade))
            .Select(g => new
            {
                g.Id,
                g.TeacherId,
                g.Title,
                Subject = IsArabic ? g.Subject.NameAr ?? g.Subject.Name : g.Subject.Name,
                Teacher = g.Teacher.User.FullName,
                g.Teacher.Bio,
                g.GradeLevel,
                g.Kind,
                g.StartDate,
                g.EndDate,
                g.MembersCount,
                g.MaxStudents,
                g.IsOpenForEnrollment,
                g.IsPrivate,
                g.Teacher.IsAcceptingBookings,
                g.Teacher.AutoApproveBookings,
                g.Teacher.MinBookingNoticeHours,
                TeacherActive = g.Teacher.User.IsActive,
                Meetings = g.Sessions
                    .Where(s => s.StartUtc > now && s.Status == SessionStatus.Scheduled)
                    .OrderBy(s => s.StartUtc)
                    .Select(s => new { s.StartUtc, s.EndUtc })
                    .ToList(),
                IsMember = g.Members.Any(m => m.StudentId == studentId && m.Status == MemberStatus.Active),
                IsPending = g.JoinRequests.Any(r => r.StudentId == studentId && r.Status == BookingRequestStatus.Pending),
                IsInvited = g.JoinRequests.Any(r => r.StudentId == studentId && r.Status == BookingRequestStatus.Invited)
            })
            .FirstOrDefaultAsync();

        if (row is null || !row.TeacherActive)
        {
            return null;
        }

        var facts = new ClassFacts(row.Id, row.TeacherId, row.Title, row.Subject, row.Teacher, row.Bio, row.GradeLevel,
            row.Kind, row.StartDate, row.EndDate, row.MembersCount, row.MaxStudents, row.IsOpenForEnrollment,
            row.IsAcceptingBookings, row.AutoApproveBookings, row.MinBookingNoticeHours, row.TeacherActive,
            [.. row.Meetings.Select(m => (m.StartUtc, m.EndUtc))]);

        var open = row.IsOpenForEnrollment && row.IsAcceptingBookings;
        var full = row.MembersCount >= row.MaxStudents;
        var state = StateOf(row.IsMember, row.IsPending, open, full);
        var cutoff = now.AddHours(row.MinBookingNoticeHours);

        string? reason = state switch
        {
            JoinState.Member => T("You are already in this class."),
            _ when row.IsPrivate => row.IsPending ? T("Your booking is waiting for the teacher to confirm it.")
                : row.IsInvited ? T("You have been invited to this session. Accept or decline it under My Classes.")
                : T("This is a private session; it cannot be joined."),
            JoinState.Pending => T("You have already asked to join. The teacher has not answered yet."),
            JoinState.Closed => T("This class is not taking new students right now."),
            JoinState.Full => T("This class is full."),
            _ when !row.Meetings.Any(m => m.StartUtc >= cutoff) => row.Meetings.Count == 0
                ? T("This class has no meetings left.")
                : T("It is too late to join: the teacher needs {0} hours' notice before a meeting.", row.MinBookingNoticeHours),
            _ => null
        };

        return new JoinCheck(facts, state, reason);
    }

    private static JoinState StateOf(bool isMember, bool isPending, bool open, bool full) =>
        isMember ? JoinState.Member
        : isPending ? JoinState.Pending
        : !open ? JoinState.Closed
        : full ? JoinState.Full
        : JoinState.CanRequest;

    // ---------- display ----------

    /// <summary>
    /// The weekly pattern as the student experiences it: built from the actual upcoming
    /// meetings in the student's own time zone, which may differ from the teacher's.
    /// </summary>
    private static IReadOnlyList<string> WeeklyPattern(WallClock clock, IEnumerable<(DateTime StartUtc, DateTime EndUtc)> meetings) =>
        [.. meetings
            .Select(m =>
            {
                var (date, start) = clock.ToLocal(m.StartUtc);
                var (_, end) = clock.ToLocal(m.EndUtc);
                return (date.DayOfWeek, start, end);
            })
            .Distinct()
            .OrderBy(p => ((int)p.DayOfWeek + 6) % 7).ThenBy(p => p.start)
            .Select(p => $"{Ui.DayName(p.DayOfWeek)} {p.start:HH\\:mm} - {p.end:HH\\:mm}")];

    private static DateTime Local(WallClock clock, DateTime utc)
    {
        var (date, time) = clock.ToLocal(utc);
        return date.ToDateTime(time);
    }
}
