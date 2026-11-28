using Microsoft.EntityFrameworkCore;
using Seyal.Data;
using Seyal.Domain.Common;
using Seyal.Domain.Entities;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Features.Common;

public class RequireVersionTests
{
    private static AppDbContext CreateContext()
        => new(
            new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql("Host=localhost;Database=unused", options => options.UseNetTopologySuite()).Options);

    [Theory, InlineData(null), InlineData(""), InlineData(" "), InlineData("invalid"), InlineData("W/\"42\""),
     InlineData("\"42\", \"43\""), InlineData("4294967296")]
    public void InvalidHeader_ReturnsBadRequestWithoutTrackingEntity(string? header)
    {
        using var db = CreateContext();
        var entity = new Shift { xmin = 42 };

        var error = Should.Throw<ApiException>(() => db.RequireVersion(entity, header));

        error.StatusCode.ShouldBe(400);
        db.ChangeTracker.Entries().ShouldBeEmpty();
    }

    [Theory, InlineData("41"), InlineData("\"41\"")]
    public void StaleHeader_RejectsEvenAnUnchangedEntity(string header)
    {
        using var db = CreateContext();
        var entity = new Shift { xmin = 42 };

        var error = Should.Throw<ApiException>(() => db.RequireVersion(entity, header));

        error.StatusCode.ShouldBe(412);
        db.ChangeTracker.Entries().ShouldBeEmpty();
    }

    [Theory, InlineData("42"), InlineData("\"42\"")]
    public void MatchingHeader_RebindsOriginalVersionWithoutChangingCurrentVersion(string header)
    {
        using var db = CreateContext();
        var entity = new Shift { xmin = 42 };
        db.Attach(entity);
        db.Entry(entity).Property(e => e.xmin).OriginalValue = 41;

        db.RequireVersion(entity, header);

        db.Entry(entity).Property(e => e.xmin).OriginalValue.ShouldBe(42u);
        entity.xmin.ShouldBe(42u);
    }
}