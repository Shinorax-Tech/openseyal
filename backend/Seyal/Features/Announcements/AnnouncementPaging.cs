namespace Seyal.Features.Announcements;

internal static class AnnouncementPaging
{
    // Only SQL-projected scalar fields can be used by the grid. Names/targets/capabilities are enriched after paging.
    public static IGridifyMapper<AnnouncementResponse> Mapper()
        => new GridifyMapper<AnnouncementResponse>()
           .AddMap("id", a => a.Id).AddMap("authorEmployeeId", a => a.AuthorEmployeeId)
           .AddMap("title", a => a.Title).AddMap("priority", a => a.Priority).AddMap("status", a => a.Status)
           .AddMap("requiresAcknowledgment", a => a.RequiresAcknowledgment)
           .AddMap("targetAllEmployees", a => a.TargetAllEmployees)
           .AddMap("publishedAt", a => a.PublishedAt).AddMap("scheduledFor", a => a.ScheduledFor)
           .AddMap("publicationFailure", a => a.PublicationFailure).AddMap("pinnedUntil", a => a.PinnedUntil)
           .AddMap("isPinned", a => a.IsPinned).AddMap("expiresAt", a => a.ExpiresAt)
           .AddMap("createdAt", a => a.CreatedAt).AddMap("updatedAt", a => a.UpdatedAt)
           .AddMap("deletedAt", a => a.DeletedAt)
           .AddMap("readAt", a => a.ReadAt).AddMap("acknowledgedAt", a => a.AcknowledgedAt)
           .AddMap("isRead", a => a.IsRead).AddMap("isAcknowledged", a => a.IsAcknowledged);

    public static async Task<Paging<T>> PageAsync<T>(IQueryable<T> query,
                                                     IGridifyQuery request,
                                                     CancellationToken ct,
                                                     IGridifyMapper<T>? mapper = null)
    {
        try { return await query.GridifyAsync(request, ct, mapper); }
        catch (Exception ex) when (ex is GridifyFilteringException or
                                         GridifyOrderingException or
                                         GridifyMapperException or
                                         GridifyQueryException or
                                         FormatException)
        {
            throw new ApiException(400, ex.Message);
        }
    }
}