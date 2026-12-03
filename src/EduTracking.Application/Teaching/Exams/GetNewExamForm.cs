using EduTracking.Application.Common.Messaging;

namespace EduTracking.Application.Teaching;

public sealed record GetNewExamFormQuery(Guid TeacherId, string CurrentUserName) : IQuery<ExamFormViewModel>;

internal sealed class GetNewExamFormQueryHandler(TeacherExamSupport shared) : IQueryHandler<GetNewExamFormQuery, ExamFormViewModel>
{
    public async Task<ExamFormViewModel> Handle(GetNewExamFormQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var currentUserName = request.CurrentUserName;
        return await shared.FillAsync(teacherId, new ExamFormViewModel(), currentUserName);
    }
}
