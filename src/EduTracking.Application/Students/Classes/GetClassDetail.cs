using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Common;
using MediatR;

namespace EduTracking.Application.Students;

public sealed record GetClassDetailQuery(Guid StudentId, int GroupId) : IQuery<ClassDetailViewModel?>;

internal sealed class GetClassDetailQueryHandler(StudentClassSupport shared, ISender sender) : IQueryHandler<GetClassDetailQuery, ClassDetailViewModel?>
{
    public async Task<ClassDetailViewModel?> Handle(GetClassDetailQuery request, CancellationToken cancellationToken)
    {
        var studentId = request.StudentId;
        var groupId = request.GroupId;

        if (await sender.Send(new GetStudentHeaderQuery(studentId)) is not { } student)
        {
            return null;
        }

        var check = await shared.CheckAsync(studentId, student.GradeLevel, groupId);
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
            WeeklyPattern = StudentClassSupport.WeeklyPattern(clock, c.Meetings),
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
}
