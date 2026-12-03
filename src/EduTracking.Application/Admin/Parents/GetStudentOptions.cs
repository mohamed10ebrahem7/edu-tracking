using EduTracking.Application.Common.Messaging;

namespace EduTracking.Application.Admin;

/// <summary>Students that can be attached as children.</summary>
public sealed record GetStudentOptionsQuery : IQuery<IReadOnlyList<StudentOption>>;

internal sealed class GetStudentOptionsQueryHandler(ParentAdminSupport shared) : IQueryHandler<GetStudentOptionsQuery, IReadOnlyList<StudentOption>>
{
    public Task<IReadOnlyList<StudentOption>> Handle(GetStudentOptionsQuery request, CancellationToken cancellationToken)
    {
        return shared.GetStudentOptionsAsync();
    }
}
