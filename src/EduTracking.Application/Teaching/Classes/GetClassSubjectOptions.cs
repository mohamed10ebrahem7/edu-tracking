using EduTracking.Application.Common.Messaging;

namespace EduTracking.Application.Teaching;

/// <summary>
/// The teacher's active subjects, plus <paramref name="keepSubjectId"/> (the subject of the
/// class being edited) even when it has since been deactivated.
/// </summary>
public sealed record GetClassSubjectOptionsQuery(Guid TeacherId, int? KeepSubjectId = null) : IQuery<IReadOnlyList<SubjectChoice>>;

internal sealed class GetClassSubjectOptionsQueryHandler(ClassGroupSupport shared) : IQueryHandler<GetClassSubjectOptionsQuery, IReadOnlyList<SubjectChoice>>
{
    public Task<IReadOnlyList<SubjectChoice>> Handle(GetClassSubjectOptionsQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var keepSubjectId = request.KeepSubjectId;
        return shared.GetSubjectOptionsAsync(teacherId, keepSubjectId);
    }
}
