using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetTeacherForEditQuery(Guid Id) : IQuery<TeacherFormViewModel?>;

internal sealed class GetTeacherForEditQueryHandler(IApplicationDbContext db, TeacherAdminSupport shared) : IQueryHandler<GetTeacherForEditQuery, TeacherFormViewModel?>
{
    public async Task<TeacherFormViewModel?> Handle(GetTeacherForEditQuery request, CancellationToken cancellationToken)
    {
        var id = request.Id;

        var teacher = await db.Teachers
            .Where(t => t.UserId == id)
            .Select(t => new TeacherFormViewModel
            {
                Id = t.UserId,
                FullName = t.User.FullName,
                UserName = t.User.UserName!,
                Email = t.User.Email,
                Phone = t.User.PhoneNumber,
                SubjectIds = t.Subjects.Select(ts => ts.SubjectId).ToList(),
                HourlyRate = t.HourlyRate,
                DefaultSessionMinutes = t.DefaultSessionMinutes,
                MinBookingNoticeHours = t.MinBookingNoticeHours,
                CancellationCutoffHours = t.CancellationCutoffHours,
                Bio = t.Bio,
                IsAcceptingBookings = t.IsAcceptingBookings,
                AutoApproveBookings = t.AutoApproveBookings
            })
            .FirstOrDefaultAsync();

        if (teacher is not null)
        {
            teacher.AvailableSubjects = await shared.GetSubjectOptionsAsync();
        }

        return teacher;
    }
}
