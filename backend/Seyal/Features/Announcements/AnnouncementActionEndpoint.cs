using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public abstract class AnnouncementActionEndpoint<TRequest>(AnnouncementService service,
                                                           AppDbContext db,
                                                           ICurrentUserService user)
    : Endpoint<TRequest, AnnouncementResponse> where TRequest : AnnouncementActionRequest
{
    protected abstract string Action { get; }

    protected virtual DateTime? Schedule(TRequest request)
        => null;

    public override async Task HandleAsync(TRequest req, CancellationToken ct)
    {
        var a = await service.TransitionAsync(req.Id, req.IfMatch, Action, Schedule(req), user, ct);
        var response = await db.Announcements.Where(x => x.Id == a.Id)
                               .Select(AnnouncementResponse.Projection(user.EmployeeId!.Value, service.Now))
                               .SingleAsync(ct);
        await service.EnrichAsync([response], user, true, ct);
        await Send.OkAsync(response, ct);
    }
}