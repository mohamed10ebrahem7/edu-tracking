using EduTracking.Application.Common.Messaging;

namespace EduTracking.Application.Admin;

public sealed record GetSubjectOptionsQuery : IQuery<IReadOnlyList<SubjectOption>>;

internal sealed class GetSubjectOptionsQueryHandler(TeacherAdminSupport shared) : IQueryHandler<GetSubjectOptionsQuery, IReadOnlyList<SubjectOption>>
{
    public Task<IReadOnlyList<SubjectOption>> Handle(GetSubjectOptionsQuery request, CancellationToken cancellationToken)
    {
        return shared.GetSubjectOptionsAsync();
    }
}
