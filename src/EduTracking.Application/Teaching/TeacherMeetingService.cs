using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// One meeting of a class: its page, its online link, and calling it off. Every query is
/// scoped to the signed-in teacher, so a teacher can never reach another teacher's meeting.
/// </summary>
public class TeacherMeetingService(IApplicationDbContext db)
{
    public const int MaxUrlLength = 500;
    public const int MaxReasonLength = 500;
    public const int MaxCommentLength = 2000;
    public const int MaxTopicsLength = 4000;
    public const int MaxHomeworkLength = 2000;

    public async Task<MeetingViewModel?> GetAsync(Guid teacherId, long sessionId, string currentUserName)
    {
        var session = await db.Sessions
            .AsNoTracking()
            .Where(s => s.Id == sessionId && s.TeacherId == teacherId)
            .Select(s => new
            {
                s.Id,
                s.ClassGroupId,
                s.ClassGroup.Title,
                Subject = IsArabic ? s.Subject.NameAr ?? s.Subject.Name : s.Subject.Name,
                s.ClassGroup.GradeLevel,
                s.Kind,
                s.StartUtc,
                s.EndUtc,
                s.Status,
                s.CancellationReason,
                s.MeetingUrl,
                HasAttendance = s.Participants.Any(),
                Topics = s.Report != null ? s.Report.TopicsCovered : null,
                Homework = s.Report != null ? s.Report.Homework : null,
                ReportUpdated = s.Report != null ? (DateTime?)(s.Report.UpdatedAtUtc ?? s.Report.CreatedAtUtc) : null
            })
            .FirstOrDefaultAsync();

        if (session is null)
        {
            return null;
        }

        var clock = await db.TeacherClockAsync(teacherId);
        var (date, start) = clock.ToLocal(session.StartUtc);
        var (_, end) = clock.ToLocal(session.EndUtc);
        var now = DateTime.UtcNow;

        return new MeetingViewModel
        {
            CurrentUserName = currentUserName,
            Subjects = await db.TeacherSubjectLineAsync(teacherId),
            SessionId = session.Id,
            GroupId = session.ClassGroupId,
            ClassName = string.IsNullOrWhiteSpace(session.Title) ? session.Subject : session.Title,
            Subject = session.Subject,
            GradeLevel = session.GradeLevel,
            Kind = session.Kind,
            Date = date,
            Start = start,
            End = end,
            ZoneName = clock.ZoneName,
            Status = session.Status,
            CancellationReason = session.CancellationReason,
            MeetingUrl = session.MeetingUrl,
            HasStarted = session.StartUtc <= now,
            HasEnded = session.EndUtc <= now,
            HasAttendance = session.HasAttendance,
            TopicsCovered = session.Topics,
            Homework = session.Homework,
            ReportSavedLocal = session.ReportUpdated is { } saved
                ? clock.ToLocal(saved) is var (savedDate, savedTime) ? savedDate.ToDateTime(savedTime) : null
                : null,
            Roster = await RosterAsync(session.Id, session.ClassGroupId, session.StartUtc, session.EndUtc)
        };
    }

    /// <summary>Sets or clears the online link students use to join.</summary>
    public async Task<GroupResult> SetLinkAsync(Guid teacherId, long sessionId, string? url)
    {
        var session = await db.Sessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.TeacherId == teacherId);
        if (session is null)
        {
            return GroupResult.Fail(T("That meeting no longer exists."));
        }

        if (session.Status is SessionStatus.Cancelled or SessionStatus.CancelledByTeacher || session.EndUtc <= DateTime.UtcNow)
        {
            return GroupResult.Fail(T("The link can only be changed before the meeting ends."));
        }

        var link = string.IsNullOrWhiteSpace(url) ? null : url.Trim();
        if (link is not null)
        {
            if (link.Length > MaxUrlLength)
            {
                return GroupResult.Fail(T("Keep the link to {0} characters.", MaxUrlLength));
            }

            if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                return GroupResult.Fail(T("Enter a full web address starting with https://."));
            }
        }

        session.MeetingUrl = link;
        await db.SaveChangesAsync();

        return GroupResult.Ok(session.ClassGroupId, link is null ? T("Online link removed.") : T("Online link saved."));
    }

    /// <summary>
    /// Calls a meeting off. The meeting stays on record as cancelled, so its students see
    /// what happened, and its time stays blocked on the schedule so nothing else lands there.
    /// </summary>
    public async Task<GroupResult> CancelAsync(Guid teacherId, long sessionId, string? reason)
    {
        var text = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (text is null)
        {
            return GroupResult.Fail(T("Tell your students why the meeting is cancelled."));
        }

        if (text.Length > MaxReasonLength)
        {
            return GroupResult.Fail(T("Keep the reason to {0} characters.", MaxReasonLength));
        }

        var session = await db.Sessions
            .Include(s => s.Slot)
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.TeacherId == teacherId);

        if (session is null)
        {
            return GroupResult.Fail(T("That meeting no longer exists."));
        }

        if (session.Status != SessionStatus.Scheduled)
        {
            return GroupResult.Fail(T("Only a scheduled meeting can be cancelled."));
        }

        if (session.EndUtc <= DateTime.UtcNow)
        {
            return GroupResult.Fail(T("This meeting has already happened."));
        }

        if (await db.SessionParticipants.AnyAsync(p => p.SessionId == sessionId))
        {
            return GroupResult.Fail(T("Attendance has already been taken for this meeting."));
        }

        session.Status = SessionStatus.CancelledByTeacher;
        session.CancellationReason = text;
        session.Slot.Status = SlotStatus.Unavailable;
        session.Slot.Note = T("Cancelled");

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return GroupResult.Fail(T("Someone changed this meeting while the page was open. Reload and try again."));
        }

        return GroupResult.Ok(session.ClassGroupId, T("Meeting cancelled. Your students will see it on their schedule."));
    }

    // ---------- attendance and feedback ----------

    /// <summary>
    /// Records attendance, minutes, a 1-5 rating and a comment for the students of a meeting.
    /// Can be edited later. Once everyone on the list is marked, the meeting is Completed.
    /// </summary>
    public async Task<GroupResult> SaveAttendanceAsync(Guid teacherId, long sessionId, IReadOnlyList<AttendanceInput> rows)
    {
        var session = await db.Sessions
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.TeacherId == teacherId);

        if (session is null)
        {
            return GroupResult.Fail(T("That meeting no longer exists."));
        }

        if (session.Status is SessionStatus.Cancelled or SessionStatus.CancelledByTeacher)
        {
            return GroupResult.Fail(T("This meeting was cancelled."));
        }

        var now = DateTime.UtcNow;
        if (session.StartUtc > now)
        {
            return GroupResult.Fail(T("Attendance can be taken once the meeting has started."));
        }

        var roster = await RosterAsync(session.Id, session.ClassGroupId, session.StartUtc, session.EndUtc);
        var onRoster = roster.Select(r => r.StudentId).ToHashSet();
        var duration = (int)Math.Ceiling((session.EndUtc - session.StartUtc).TotalMinutes);

        foreach (var row in rows)
        {
            if (!onRoster.Contains(row.StudentId))
            {
                return GroupResult.Fail(T("One of the students is not in this meeting."));
            }

            if (!Enum.IsDefined(row.Attendance))
            {
                return GroupResult.Fail(T("Choose present, late, absent or excused."));
            }

            if (row.Rating is < 1 or > 5)
            {
                return GroupResult.Fail(T("Ratings go from 1 to 5."));
            }

            if (row.MinutesAttended is < 0 || row.MinutesAttended > duration)
            {
                return GroupResult.Fail(T("Minutes attended must be between 0 and {0}.", duration));
            }

            if (row.Comment?.Trim().Length > MaxCommentLength)
            {
                return GroupResult.Fail(T("Keep comments to {0} characters.", MaxCommentLength));
            }
        }

        var existing = await db.SessionParticipants
            .Where(p => p.SessionId == sessionId)
            .ToDictionaryAsync(p => p.StudentId);

        foreach (var row in rows.DistinctBy(r => r.StudentId))
        {
            var attended = row.Attendance is AttendanceStatus.Present or AttendanceStatus.Late;
            var comment = string.IsNullOrWhiteSpace(row.Comment) ? null : row.Comment.Trim();

            if (!existing.TryGetValue(row.StudentId, out var participant))
            {
                if (row.Attendance == AttendanceStatus.NotMarked)
                {
                    continue;
                }

                participant = new SessionParticipant
                {
                    SessionId = sessionId,
                    StudentId = row.StudentId,
                    Status = ParticipantStatus.Confirmed,
                    BookedByUserId = teacherId,
                    BookedAtUtc = now,
                    Price = session.DefaultPrice
                };
                db.SessionParticipants.Add(participant);
                existing[row.StudentId] = participant;
            }

            participant.Attendance = row.Attendance;
            participant.MinutesAttended = attended ? row.MinutesAttended : null;
            participant.PerformanceRating = attended ? row.Rating : null;
            participant.TeacherComment = comment;
            participant.IsVisibleToParent = row.VisibleToParent;
            participant.MarkedByUserId = teacherId;
            participant.MarkedAtUtc = now;
        }

        session.SeatsTaken = existing.Count;

        var everyoneMarked = roster.Count > 0
            && roster.All(r => existing.TryGetValue(r.StudentId, out var p) && p.Attendance != AttendanceStatus.NotMarked);
        session.Status = everyoneMarked ? SessionStatus.Completed : SessionStatus.Scheduled;

        await db.SaveChangesAsync();

        return GroupResult.Ok(session.ClassGroupId, everyoneMarked
            ? T("Attendance saved. The meeting is complete.")
            : T("Attendance saved. Some students are not marked yet."));
    }

    // ---------- session report ----------

    /// <summary>
    /// Writes or updates what was covered and the homework. It is the same for the whole
    /// class; per-student notes belong in the attendance comments.
    /// </summary>
    public async Task<GroupResult> SaveReportAsync(Guid teacherId, long sessionId, string? topics, string? homework)
    {
        var covered = string.IsNullOrWhiteSpace(topics) ? null : topics.Trim();
        var work = string.IsNullOrWhiteSpace(homework) ? null : homework.Trim();

        if (covered is null)
        {
            return GroupResult.Fail(T("Write what the meeting covered."));
        }

        if (covered.Length > MaxTopicsLength)
        {
            return GroupResult.Fail(T("Keep the topics to {0} characters.", MaxTopicsLength));
        }

        if (work?.Length > MaxHomeworkLength)
        {
            return GroupResult.Fail(T("Keep the homework to {0} characters.", MaxHomeworkLength));
        }

        var session = await db.Sessions
            .Include(s => s.Report)
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.TeacherId == teacherId);

        if (session is null)
        {
            return GroupResult.Fail(T("That meeting no longer exists."));
        }

        if (session.Status is SessionStatus.Cancelled or SessionStatus.CancelledByTeacher)
        {
            return GroupResult.Fail(T("This meeting was cancelled."));
        }

        if (session.StartUtc > DateTime.UtcNow)
        {
            return GroupResult.Fail(T("The report can be written once the meeting has started."));
        }

        if (session.Report is null)
        {
            db.SessionReports.Add(new SessionReport
            {
                SessionId = sessionId,
                TopicsCovered = covered,
                Homework = work,
                CreatedByUserId = teacherId
            });
        }
        else
        {
            session.Report.TopicsCovered = covered;
            session.Report.Homework = work;
        }

        await db.SaveChangesAsync();

        return GroupResult.Ok(session.ClassGroupId, T("Report saved. Your students can read it under Past sessions."));
    }

    /// <summary>
    /// Members of the class at the time of the meeting (joined before it ended, and still in
    /// the class or left only after it started), plus anyone already marked for it. This is
    /// the same rule the student schedule uses to decide which meetings are theirs.
    /// </summary>
    internal async Task<IReadOnlyList<MeetingStudentRow>> RosterAsync(long sessionId, int groupId, DateTime startUtc, DateTime endUtc)
    {
        var members = await db.ClassGroupMembers
            .AsNoTracking()
            .Where(m => m.ClassGroupId == groupId
                && m.JoinedAtUtc <= endUtc
                && (m.Status == MemberStatus.Active || (m.EndedAtUtc != null && startUtc < m.EndedAtUtc)))
            .Select(m => new MeetingStudentRow(m.StudentId, m.Student.User.FullName, m.Student.GradeLevel, m.Status))
            .ToListAsync();

        var marked = await db.SessionParticipants
            .AsNoTracking()
            .Where(p => p.SessionId == sessionId && p.Status == ParticipantStatus.Confirmed)
            .Select(p => new
            {
                Row = new MeetingStudentRow(p.StudentId, p.Student.User.FullName, p.Student.GradeLevel, null),
                p.Attendance,
                p.MinutesAttended,
                p.PerformanceRating,
                p.TeacherComment,
                p.IsVisibleToParent
            })
            .ToListAsync();

        var byStudent = marked.ToDictionary(m => m.Row.StudentId);

        return [.. members
            .Concat(marked.Select(m => m.Row).Where(p => members.All(m => m.StudentId != p.StudentId)))
            .Select(r => byStudent.TryGetValue(r.StudentId, out var m)
                ? r with
                {
                    Attendance = m.Attendance,
                    MinutesAttended = m.MinutesAttended,
                    Rating = m.PerformanceRating,
                    Comment = m.TeacherComment,
                    VisibleToParent = m.IsVisibleToParent
                }
                : r)
            .OrderBy(r => r.Name)];
    }
}
