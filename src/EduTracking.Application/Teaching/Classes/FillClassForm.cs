using EduTracking.Application.Common.Messaging;

namespace EduTracking.Application.Teaching;

public sealed record FillClassFormQuery(Guid TeacherId, ClassGroupFormViewModel Form, string CurrentUserName) : IQuery<ClassGroupFormViewModel>;

internal sealed class FillClassFormQueryHandler(ClassGroupSupport shared) : IQueryHandler<FillClassFormQuery, ClassGroupFormViewModel>
{
    public Task<ClassGroupFormViewModel> Handle(FillClassFormQuery request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var form = request.Form;
        var currentUserName = request.CurrentUserName;
        return shared.FillChoicesAsync(teacherId, form, currentUserName);
    }
}
