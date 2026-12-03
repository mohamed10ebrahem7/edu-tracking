using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetParentForEditQuery(Guid Id) : IQuery<ParentFormViewModel?>;

internal sealed class GetParentForEditQueryHandler(IApplicationDbContext db, ParentAdminSupport shared) : IQueryHandler<GetParentForEditQuery, ParentFormViewModel?>
{
    public async Task<ParentFormViewModel?> Handle(GetParentForEditQuery request, CancellationToken cancellationToken)
    {
        var id = request.Id;

        var parent = await db.Parents
            .Where(p => p.UserId == id)
            .Select(p => new ParentFormViewModel
            {
                Id = p.UserId,
                FullName = p.User.FullName,
                UserName = p.User.UserName!,
                Email = p.User.Email,
                Phone = p.User.PhoneNumber,
                StudentIds = p.Children.Select(c => c.StudentId).ToList(),
                Relationship = p.Children.Select(c => c.Relationship).FirstOrDefault()!,
                IsPrimaryContact = p.Children.Any(c => c.IsPrimaryContact)
            })
            .FirstOrDefaultAsync();

        if (parent is not null)
        {
            if (string.IsNullOrEmpty(parent.Relationship))
            {
                parent.Relationship = ParentRelationship.Guardian;
            }

            parent.AvailableStudents = await shared.GetStudentOptionsAsync();
        }

        return parent;
    }
}
