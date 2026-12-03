using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>
/// Writes or updates what was covered and the homework. It is the same for the whole
/// class; per-student notes belong in the attendance comments.
/// </summary>
public sealed record SaveSessionReportCommand(Guid TeacherId, long SessionId, string? Topics, string? Homework) : ICommand<GroupResult>;

internal sealed class SaveSessionReportCommandHandler(IApplicationDbContext db) : ICommandHandler<SaveSessionReportCommand, GroupResult>
{
    public async Task<GroupResult> Handle(SaveSessionReportCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var sessionId = request.SessionId;
        var topics = request.Topics;
        var homework = request.Homework;

        var covered = string.IsNullOrWhiteSpace(topics) ? null : topics.Trim();
        var work = string.IsNullOrWhiteSpace(homework) ? null : homework.Trim();

        if (covered is null)
        {
            return GroupResult.Fail(T("Write what the meeting covered."));
        }

        if (covered.Length > TeacherMeetingSupport.MaxTopicsLength)
        {
            return GroupResult.Fail(T("Keep the topics to {0} characters.", TeacherMeetingSupport.MaxTopicsLength));
        }

        if (work?.Length > TeacherMeetingSupport.MaxHomeworkLength)
        {
            return GroupResult.Fail(T("Keep the homework to {0} characters.", TeacherMeetingSupport.MaxHomeworkLength));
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
}
