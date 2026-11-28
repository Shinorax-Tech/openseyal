using Seyal.Features.Common;

namespace Seyal.Features.Notifications.Inbox;

public sealed class InboxGroup : SubGroup<NotificationGroup>
{
    public InboxGroup()
    {
        Configure(
            "inbox",
            ep =>
            {
                ep.ClaimsAll("seyal_user_id", "organization_id", "employee_id");
                ep.Description(x => x.WithTags("Notification Inbox"));
            });
    }
}

public sealed class ListInboxEndpoint(InboxService inbox) : Endpoint<InboxListRequest, InboxListResponse>
{
    public override void Configure()
    {
        Get("");
        Group<InboxGroup>();
    }

    public override async Task HandleAsync(InboxListRequest req, CancellationToken ct)
    {
        await Send.OkAsync(await inbox.ListAsync(req, ct), ct);
    }
}

public sealed class GetInboxItemEndpoint(InboxService inbox) : Endpoint<InboxItemRequest, InAppNotificationResponse>
{
    public override void Configure()
    {
        Get("{id:guid}");
        Group<InboxGroup>();
    }

    public override async Task HandleAsync(InboxItemRequest req, CancellationToken ct)
        => await Send.OkAsync(await inbox.GetAsync(req.Id, ct), ct);
}

public sealed class ReadInboxItemEndpoint(InboxService inbox) : Endpoint<InboxItemRequest, InAppNotificationResponse>
{
    public override void Configure()
    {
        Post("{id:guid}/read");
        Group<InboxGroup>();
    }

    public override async Task HandleAsync(InboxItemRequest req, CancellationToken ct)
    {
        await Send.OkAsync(await inbox.SetReadAsync(req.Id, true, ct), ct);
    }
}

public sealed class UnreadInboxItemEndpoint(InboxService inbox) : Endpoint<InboxItemRequest, InAppNotificationResponse>
{
    public override void Configure()
    {
        Post("{id:guid}/unread");
        Group<InboxGroup>();
    }

    public override async Task HandleAsync(InboxItemRequest req, CancellationToken ct)
    {
        await Send.OkAsync(await inbox.SetReadAsync(req.Id, false, ct), ct);
    }
}

public sealed class ReadAllInboxEndpoint(InboxService inbox) : Endpoint<InboxBulkRequest, InboxBulkResponse>
{
    public override void Configure()
    {
        Post("read-all");
        Group<InboxGroup>();
    }

    public override async Task HandleAsync(InboxBulkRequest req, CancellationToken ct)
    {
        await Send.OkAsync(await inbox.ReadAllAsync(req, ct), ct);
    }
}

public sealed class SeeInboxEndpoint(InboxService inbox) : Endpoint<InboxSeenRequest, InboxBulkResponse>
{
    public override void Configure()
    {
        Post("seen");
        Group<InboxGroup>();
    }

    public override async Task HandleAsync(InboxSeenRequest req, CancellationToken ct)
    {
        await Send.OkAsync(await inbox.SeenAsync(req, ct), ct);
    }
}

public sealed class ArchiveReadInboxEndpoint(InboxService inbox)
    : Endpoint<InboxArchiveReadRequest, InboxArchiveReadResponse>
{
    public override void Configure()
    {
        Post("archive-read");
        Group<InboxGroup>();
    }

    public override async Task HandleAsync(InboxArchiveReadRequest req, CancellationToken ct)
    {
        await Send.OkAsync(await inbox.ArchiveReadAsync(req, ct), ct);
    }
}

public sealed class BatchReadInboxEndpoint(InboxService inbox) : Endpoint<InboxBatchReadRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("batch/read");
        Group<InboxGroup>();
        Description(d => d.Produces<BatchOperationResponse>(207));
    }

    public override async Task HandleAsync(InboxBatchReadRequest req, CancellationToken ct)
    {
        await Send.ResponseAsync(await inbox.BatchReadAsync(req, ct), StatusCodes.Status207MultiStatus, ct);
    }
}

public sealed class InboxSummaryEndpoint(InboxService inbox) : EndpointWithoutRequest<InboxSummary>
{
    public override void Configure()
    {
        Get("summary");
        Group<InboxGroup>();
    }

    public override async Task HandleAsync(CancellationToken ct)
        => await Send.OkAsync(await inbox.SummaryAsync(ct), ct);
}

public sealed class ArchiveInboxItemEndpoint(InboxService inbox) : Endpoint<ArchiveInboxItemRequest>
{
    public override void Configure()
    {
        Delete("{id:guid}");
        Group<InboxGroup>();
    }

    public override async Task HandleAsync(ArchiveInboxItemRequest req, CancellationToken ct)
    {
        await inbox.ArchiveAsync(req.Id, req.IfMatch, ct);
        await Send.NoContentAsync(ct);
    }
}