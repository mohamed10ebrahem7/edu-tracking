using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record GetSubjectForEditQuery(int Id) : IQuery<SubjectFormViewModel?>;

internal sealed class GetSubjectForEditQueryHandler(IApplicationDbContext db) : IQueryHandler<GetSubjectForEditQuery, SubjectFormViewModel?>
{
    public async Task<SubjectFormViewModel?> Handle(GetSubjectForEditQuery request, CancellationToken cancellationToken)
    {
        var id = request.Id;
        return await db.Subjects
            .Where(s => s.Id == id)
            .Select(s => new SubjectFormViewModel
            {
                Id = s.Id,
                Name = s.Name,
                NameAr = s.NameAr ?? "",
                Code = s.Code,
                Description = s.Description,
                IsActive = s.IsActive
            })
            .FirstOrDefaultAsync();
    }
}
