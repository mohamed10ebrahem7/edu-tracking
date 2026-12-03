using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;

namespace EduTracking.Application.Admin;

public sealed record CreateSubjectCommand(SubjectFormViewModel Form) : ICommand<SubjectResult>;

internal sealed class CreateSubjectCommandHandler(IApplicationDbContext db, AdminSubjectSupport shared) : ICommandHandler<CreateSubjectCommand, SubjectResult>
{
    public async Task<SubjectResult> Handle(CreateSubjectCommand request, CancellationToken cancellationToken)
    {
        var form = request.Form;

        var subject = new Subject();
        var error = await shared.ApplyAsync(subject, form);
        if (error is not null)
        {
            return SubjectResult.Fail(error);
        }

        db.Subjects.Add(subject);
        await db.SaveChangesAsync();
        form.Id = subject.Id;
        return SubjectResult.Ok();
    }
}
