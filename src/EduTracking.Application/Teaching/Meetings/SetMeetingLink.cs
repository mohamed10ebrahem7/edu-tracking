using EduTracking.Application.Common.Messaging;
using EduTracking.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduTracking.Application.Teaching;

/// <summary>Sets or clears the online link students use to join.</summary>
public sealed record SetMeetingLinkCommand(Guid TeacherId, long SessionId, string? Url) : ICommand<GroupResult>;

internal sealed class SetMeetingLinkCommandHandler(IApplicationDbContext db) : ICommandHandler<SetMeetingLinkCommand, GroupResult>
{
    public async Task<GroupResult> Handle(SetMeetingLinkCommand request, CancellationToken cancellationToken)
    {
        var teacherId = request.TeacherId;
        var sessionId = request.SessionId;
        var url = request.Url;

        var session = await db.Sessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.TeacherId == teacherId);
        if (session is null)
        {
            return GroupResult.Fail(T("That meeting no longer exists."));
        }

        if (session.Status is SessionStatus.Cancelled or SessionStatus.CancelledByTeacher || session.EndUtc <= DateTime.UtcNow)
        {
            return GroupResult.Fail(T("The link can only be changed before the meeting ends."));
        }

        var link = string.IsNullOrWhiteSpace(url) ? null : url.Trim();
        if (link is not null)
        {
            if (link.Length > TeacherMeetingSupport.MaxUrlLength)
            {
                return GroupResult.Fail(T("Keep the link to {0} characters.", TeacherMeetingSupport.MaxUrlLength));
            }

            if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                return GroupResult.Fail(T("Enter a full web address starting with https://."));
            }
        }

        session.MeetingUrl = link;
        await db.SaveChangesAsync();

        return GroupResult.Ok(session.ClassGroupId, link is null ? T("Online link removed.") : T("Online link saved."));
    }
}
