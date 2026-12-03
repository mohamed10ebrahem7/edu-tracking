using EduTracking.Application.Common.Messaging;

namespace EduTracking.Application.Admin;

public sealed record GetActivityLogQuery(Guid AdminId, string CurrentUserName, ActivityKind? Kind, int Page) : IQuery<AdminActivityLogViewModel>;

internal sealed class GetActivityLogQueryHandler(AdminActivityFeed activity, AdminLookups classes) : IQueryHandler<GetActivityLogQuery, AdminActivityLogViewModel>
{
    public async Task<AdminActivityLogViewModel> Handle(GetActivityLogQuery request, CancellationToken cancellationToken)
    {
        var adminId = request.AdminId;
        var currentUserName = request.CurrentUserName;
        var kind = request.Kind;
        var page = request.Page;

        page = Math.Max(1, page);
        var clock = await classes.AdminClockAsync(adminId);
        var now = DateTime.UtcNow;
        var entries = await activity.GetAsync(AdminActivityLogViewModel.PageSize + 1, (page - 1) * AdminActivityLogViewModel.PageSize, kind);

        return new AdminActivityLogViewModel
        {
            CurrentUserName = currentUserName,
            ZoneName = clock.ZoneName,
            Kind = kind,
            Page = page,
            HasMore = entries.Count > AdminActivityLogViewModel.PageSize,
            Entries = [.. entries.Take(AdminActivityLogViewModel.PageSize).Select(e =>
            {
                var (date, time) = clock.ToLocal(e.AtUtc);
                return new ActivityLogRow(date.ToDateTime(time), AdminActivityFeed.TimeAgo(e.AtUtc, now), e);
            })]
        };
    }
}
