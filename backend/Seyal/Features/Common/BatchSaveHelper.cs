using Microsoft.EntityFrameworkCore.Infrastructure;
using Seyal.Data;

namespace Seyal.Features.Common;

public static class BatchSaveHelper
{
    // For independent single mutations/background jobs. Batch endpoints reuse their request context.
    public static AppDbContext CreateItemContext(AppDbContext source)
        => new((DbContextOptions<AppDbContext>)source.GetService<IDbContextOptions>(), timeProvider: source.Clock)
        {
            CurrentOrganizationId = source.CurrentOrganizationId,
            AuditUserId = source.AuditUserId,
            AuditEmployeeId = source.AuditEmployeeId
        };

    public static async Task SaveCreatedAsync<TEntity>(AppDbContext db,
                                                       BatchOperationResponse response,
                                                       List<TEntity> entities,
                                                       CancellationToken ct)
        where TEntity : BaseEntity
    {
        if (entities.Count == 0)
            return;

        var successes = response.Successful.ToArray();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        for (var i = 0; i < entities.Count; i++)
        {
            await using var item = await BatchItemSavepoint.BeginAsync(db, response, successes[i].Index, ct);
            db.Add(entities[i]);

            if (await item.SaveAsync(ct))
            {
                successes[i].Id = entities[i].Id;
                successes[i].ConcurrencyToken = entities[i].xmin.ToString();
            }
        }
        await transaction.CommitAsync(ct);
    }
}