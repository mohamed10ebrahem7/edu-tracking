using EduTracking.Application.Common.Messaging;
using EduTracking.Domain.Common;
using MediatR;

namespace EduTracking.Application.Students;

/// <param name="forParent">
/// True when a parent is looking: ratings the teacher kept from parents are left out of
/// the averages. Attendance and released exam results are shown either way.
/// </param>
public sealed record GetStudentReportQuery(Guid StudentId, bool ForParent = false) : IQuery<StudentReportViewModel?>;

internal sealed class GetStudentReportQueryHandler(StudentReportSupport shared, ISender sender) : IQueryHandler<GetStudentReportQuery, StudentReportViewModel?>
{
    public async Task<StudentReportViewModel?> Handle(GetStudentReportQuery request, CancellationToken cancellationToken)
    {
        var studentId = request.StudentId;
        var forParent = request.ForParent;

        if (await sender.Send(new GetStudentHeaderQuery(studentId)) is not { } student)
        {
            return null;
        }

        var clock = new WallClock(student.TimeZoneId);
        var results = await shared.LoadResultsAsync(studentId, clock);
        var attendance = await shared.LoadAttendanceAsync(studentId, forParent);
        var upcoming = await shared.LoadUpcomingExamsAsync(studentId, student.GradeLevel, clock);

        var overall = new SubjectAttendanceRow(N("All subjects"),
            attendance.Sum(a => a.Present), attendance.Sum(a => a.Late), attendance.Sum(a => a.Absent),
            attendance.Sum(a => a.Excused), await shared.AverageRatingAsync(studentId, forParent));

        return student.Apply(new StudentReportViewModel
        {
            ZoneName = clock.ZoneName,
            Results = results,
            UpcomingExams = upcoming,
            AttendanceBySubject = attendance,
            Overall = overall,
            Stats = StudentReportSupport.BuildStats(results, overall)
        });
    }
}
