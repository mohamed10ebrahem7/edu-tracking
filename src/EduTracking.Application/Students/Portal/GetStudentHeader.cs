using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Students;

/// <summary>Null when the account has no student profile or has been deactivated.</summary>
public sealed record GetStudentHeaderQuery(Guid StudentId) : IQuery<StudentProfileHeader?>;

internal sealed class GetStudentHeaderQueryHandler(IApplicationDbContext db) : IQueryHandler<GetStudentHeaderQuery, StudentProfileHeader?>
{
    public Task<StudentProfileHeader?> Handle(GetStudentHeaderQuery request, CancellationToken cancellationToken)
    {
        var studentId = request.StudentId;
        return db.Students
            .AsNoTracking()
            .Where(s => s.UserId == studentId && s.User.IsActive)
            .Select(s => new StudentProfileHeader(s.UserId, s.User.FullName, s.GradeLevel, s.User.TimeZoneId))
            .FirstOrDefaultAsync();
    }
}
