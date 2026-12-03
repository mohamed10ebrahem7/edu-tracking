using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

public sealed record GetMeetingQuery(Guid TeacherId, long SessionId, string CurrentUserName) : IQuery<MeetingViewModel?>;

internal sealed class GetMeetingQueryHandler(IApplicationDbContext db, TeacherMeetingSupport shared) : IQueryHandler<GetMeetingQuery, MeetingViewModel?>
{
    public async Task<MeetingViewModel?> Handle(GetMeetingQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var sessionId = request.SessionId;
        var currentUserName = request.CurrentUserName;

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
            Roster = await shared.RosterAsync(session.Id, session.ClassGroupId, session.StartUtc, session.EndUtc)
        };
    }
}
