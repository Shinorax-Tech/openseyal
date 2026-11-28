using Microsoft.EntityFrameworkCore;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Features.Common;

public class RequireVersionPersistenceTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ChangeAfterVersionValidation_StillFailsAtSaveAndPreservesConcurrentWrite()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var shift = new Shift
            {
                OrganizationId = DefaultOrganizationId, Name = $"Race-{Guid.NewGuid():N}",
                StartTime = new(9, 0), EndTime = new(17, 0)
            };
            db.Shifts.Add(shift);
            await db.SaveChangesAsync();
            db.RequireVersion(shift, ConcurrencyTokenHelper.ToHeader(shift.xmin));

            await using (var concurrent = BatchSaveHelper.CreateItemContext(db))
            {
                var other = await concurrent.Shifts.SingleAsync(s => s.Id == shift.Id);
                other.Name = "Concurrent change";
                await concurrent.SaveChangesAsync();
            }

            shift.Name = "Losing change";
            await Should.ThrowAsync<DbUpdateConcurrencyException>(() => db.SaveChangesAsync());

            var persisted = await db.Shifts.AsNoTracking().SingleAsync(s => s.Id == shift.Id);
            persisted.Name.ShouldBe("Concurrent change");
        });
    }
}