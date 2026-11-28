using Seyal.Features.Common;

namespace Seyal.Data;

public static class AppDbContextConcurrencyExtensions
{
    public static void RequireVersion<T>(this AppDbContext dbContext, T entity, string? ifMatchHeader)
        where T : BaseEntity
    {
        if (string.IsNullOrWhiteSpace(ifMatchHeader) ||
            !ConcurrencyTokenHelper.TryParseHeader(ifMatchHeader, out var xmin))
            throw new ApiException(400, "Invalid or missing If-Match header.");

        if (entity.xmin != xmin)
            throw new ApiException(412, "The resource or a dependency changed concurrently.");

        dbContext.Entry(entity).Property(e => e.xmin).OriginalValue = xmin;
    }
}