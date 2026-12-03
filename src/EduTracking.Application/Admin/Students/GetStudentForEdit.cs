using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetStudentForEditQuery(Guid Id) : IQuery<StudentFormViewModel?>;

internal sealed class GetStudentForEditQueryHandler(IApplicationDbContext db, StudentAdminSupport shared) : IQueryHandler<GetStudentForEditQuery, StudentFormViewModel?>
{
    public async Task<StudentFormViewModel?> Handle(GetStudentForEditQuery request, CancellationToken cancellationToken)
    {
        var id = request.Id;

        var student = await db.Students
            .Where(s => s.UserId == id)
            .Select(s => new StudentFormViewModel
            {
                Id = s.UserId,
                FullName = s.User.FullName,
                UserName = s.User.UserName!,
                Email = s.User.Email,
                Phone = s.User.PhoneNumber,
                GradeLevel = s.GradeLevel,
                DateOfBirth = s.DateOfBirth,
                School = s.School,
                Notes = s.Notes,
                ParentIds = s.Parents.Select(ps => ps.ParentId).ToList()
            })
            .FirstOrDefaultAsync();

        if (student is not null)
        {
            student.AvailableParents = await shared.GetParentOptionsAsync();
        }

        return student;
    }
}
