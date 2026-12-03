using EduTracking.Application.Common.Messaging;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Admin;

public sealed record UpdateSubjectCommand(SubjectFormViewModel Form) : ICommand<SubjectResult>;

internal sealed class UpdateSubjectCommandHandler(IApplicationDbContext db, AdminSubjectSupport shared) : ICommandHandler<UpdateSubjectCommand, SubjectResult>
{
    public async Task<SubjectResult> Handle(UpdateSubjectCommand request, CancellationToken cancellationToken)
    {
        var form = request.Form;

        var subject = await db.Subjects.FirstOrDefaultAsync(s => s.Id == form.Id);
        if (subject is null)
        {
            return SubjectResult.Fail(T("That subject no longer exists."));
        }

        var error = await shared.ApplyAsync(subject, form);
        if (error is not null)
        {
            return SubjectResult.Fail(error);
        }

        await db.SaveChangesAsync();
        return SubjectResult.Ok();
    }
}
