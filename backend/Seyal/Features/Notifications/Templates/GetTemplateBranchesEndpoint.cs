using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Notifications.Templates;

public class GetTemplateBranchesRequest : GridifyQuery;

[ApiResource("NotificationTemplateBranches")]
public class TemplateBranchResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class GetTemplateBranchesEndpoint(AppDbContext db, ICurrentUserService currentUser)
    : Endpoint<GetTemplateBranchesRequest, Paging<TemplateBranchResponse>>
{
    public override void Configure()
    {
        Get("templates/branches");
        Group<NotificationGroup>();
        Policies(AppPermissions.NotificationTemplatesManage);
    }

    public override async Task HandleAsync(GetTemplateBranchesRequest req, CancellationToken ct)
    {
        var result = await db.Branches.AuthorizeScope(currentUser, AppPermissions.NotificationTemplatesManage)
                             .AsNoTracking().Select(b => new TemplateBranchResponse { Id = b.Id, Name = b.Name })
                             .GridifyAsync(req, ct);
        await Send.OkAsync(result, ct);
    }
}