using EduTracking.Application.Common.Messaging;

namespace EduTracking.Application.Admin;

/// <summary>Parent accounts that can be attached as guardians.</summary>
public sealed record GetParentOptionsQuery : IQuery<IReadOnlyList<ParentOption>>;

internal sealed class GetParentOptionsQueryHandler(StudentAdminSupport shared) : IQueryHandler<GetParentOptionsQuery, IReadOnlyList<ParentOption>>
{
    public Task<IReadOnlyList<ParentOption>> Handle(GetParentOptionsQuery request, CancellationToken cancellationToken)
    {
        return shared.GetParentOptionsAsync();
    }
}
