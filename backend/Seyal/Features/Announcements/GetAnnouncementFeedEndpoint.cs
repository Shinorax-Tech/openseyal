using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class GetAnnouncementFeedEndpoint(AnnouncementAudienceService audience,
                                                AnnouncementService service,
                                                ICurrentUserService user)
    : Endpoint<AnnouncementFeedQuery, AnnouncementFeedResponse>
{
    public override void Configure()
    {
        Get("feed");
        Group<AnnouncementsGroup>();
        ClaimsAll("organization_id", "employee_id");
    }

    public override async Task HandleAsync(AnnouncementFeedQuery req, CancellationToken ct)
    {
        if (req.Page > 1 || req.Page < 0 || req.PageSize < 0 || req.PageSize > 100)
        {
            throw new ApiException(
                400,
                "Use Before for older posts; PageSize must be between 1 and 100 (or omitted).");
        }

        var size = req.PageSize == 0 ? 20 : req.PageSize;
        var cursor = req.Before == null ? null : DecodeCursor(req.Before);
        var now = service.Now;
        var visible = await audience.FeedAsync(user.EmployeeId!.Value, now, ct);
        var query = visible.AsNoTracking().Select(AnnouncementResponse.Projection(user.EmployeeId.Value, now));
        var mapper = AnnouncementPaging.Mapper();

        try
        {
            query = query.ApplyFiltering(req.Filter, mapper);
            var count = await query.CountAsync(ct);

            if (cursor != null)
            {
                query = query.Where(a => a.PublishedAt < cursor.PublishedAt ||
                                         (a.PublishedAt == cursor.PublishedAt && a.Id.CompareTo(cursor.Id) < 0));
            }

            // Select the closest older rows using the same database UUID ordering as the cursor predicate.
            var batch = await query.OrderByDescending(a => a.PublishedAt).ThenByDescending(a => a.Id)
                                   .Take(size + 1).ToArrayAsync(ct);
            var hasMore = batch.Length > size;
            var rows = batch.Take(size).ToArray();
            var oldest = rows.LastOrDefault();
            var olderCursor = hasMore && oldest != null
                                  ? WebEncoders.Base64UrlEncode(
                                      JsonSerializer.SerializeToUtf8Bytes(
                                          new FeedCursor(oldest.PublishedAt!.Value, oldest.Id)))
                                  : null;

            // OrderBy controls presentation within the chronological batch, preserving its cursor boundary.
            rows = rows.AsQueryable().ApplyOrdering(
                string.IsNullOrWhiteSpace(req.OrderBy) ? "publishedAt asc,id asc" : req.OrderBy + ",id asc",
                mapper).ToArray();
            await service.EnrichAsync(rows, user, false, ct);
            await Send.OkAsync(new(count, rows, hasMore, olderCursor), ct);
        }
        catch (Exception ex) when (ex is GridifyFilteringException or
                                         GridifyOrderingException or
                                         GridifyMapperException or
                                         GridifyQueryException or
                                         FormatException)
        {
            throw new ApiException(400, ex.Message);
        }
    }

    private static FeedCursor DecodeCursor(string value)
    {
        try
        {
            if (value.Length > 512)
                throw new FormatException();

            var cursor = JsonSerializer.Deserialize<FeedCursor>(WebEncoders.Base64UrlDecode(value));

            if (cursor == null ||
                cursor.Id == Guid.Empty ||
                cursor.PublishedAt.Kind != DateTimeKind.Utc ||
                cursor.PublishedAt == default ||
                cursor.PublishedAt.Ticks % 10 != 0)
                throw new FormatException();

            return cursor;
        }
        catch (Exception ex) when (ex is FormatException or JsonException or ArgumentException)
        {
            throw new ApiException(400, "Invalid Before cursor.");
        }
    }

    private sealed record FeedCursor(DateTime PublishedAt, Guid Id);
}