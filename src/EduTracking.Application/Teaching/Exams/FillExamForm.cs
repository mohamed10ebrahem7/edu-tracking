using EduTracking.Application.Common.Messaging;

namespace EduTracking.Application.Teaching;

/// <summary>Puts the subject list and topbar details back on a form being redisplayed.</summary>
public sealed record FillExamFormQuery(Guid TeacherId, ExamFormViewModel Form, string CurrentUserName) : IQuery<ExamFormViewModel>;

internal sealed class FillExamFormQueryHandler(TeacherExamSupport shared) : IQueryHandler<FillExamFormQuery, ExamFormViewModel>
{
    public Task<ExamFormViewModel> Handle(FillExamFormQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var form = request.Form;
        var currentUserName = request.CurrentUserName;
        return shared.FillAsync(teacherId, form, currentUserName);
    }
}
