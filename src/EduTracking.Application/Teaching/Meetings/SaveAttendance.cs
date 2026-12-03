using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// Records attendance, minutes, a 1-5 rating and a comment for the students of a meeting.
/// Can be edited later. Once everyone on the list is marked, the meeting is Completed.
/// </summary>
public sealed record SaveAttendanceCommand(Guid TeacherId, long SessionId, IReadOnlyList<AttendanceInput> Rows) : ICommand<GroupResult>;

internal sealed class SaveAttendanceCommandHandler(IApplicationDbContext db, TeacherMeetingSupport shared) : ICommandHandler<SaveAttendanceCommand, GroupResult>
{
    public async Task<GroupResult> Handle(SaveAttendanceCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var sessionId = request.SessionId;
        var rows = request.Rows;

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

        var roster = await shared.RosterAsync(session.Id, session.ClassGroupId, session.StartUtc, session.EndUtc);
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

            if (row.Comment?.Trim().Length > TeacherMeetingSupport.MaxCommentLength)
            {
                return GroupResult.Fail(T("Keep comments to {0} characters.", TeacherMeetingSupport.MaxCommentLength));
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
}
