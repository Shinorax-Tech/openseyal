using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Addresses;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Addresses;

public class UpdateBranchAddressTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateBranchAddress_NewAddress_CreatesAndReturnsCreated()
    {
        var branchId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId, Name = "Branch No Address",
                Code = $"NA-{Guid.NewGuid():N}"[..10]
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
            branchId = branch.Id;
        });

        var request = new UpsertAddressRequest
        {
            Id = branchId,
            AddressLine = "100 New Road",
            City = "Tech City",
            State = "WA",
            Zip = "98001",
            Country = "USA",
            Lat = 47.6062,
            Long = -122.3321
        };

        var client = CreateIdempotentClient();

        var (rsp, res) = await client.PUTAsync<UpdateBranchAddressEndpoint, UpsertAddressRequest, AddressDto>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.AddressLine.ShouldBe("100 New Road");
        res.City.ShouldBe("Tech City");
        res.Lat.ShouldBe(47.6062);
        res.ConcurrencyToken.ShouldNotBeNullOrEmpty();

        var savedAddress = await ExecuteDbContextAsync(async db =>
                               await db.Addresses.AsNoTracking().FirstOrDefaultAsync(a => a.BranchId == branchId));
        savedAddress.ShouldNotBeNull();
        savedAddress.AddressLine.ShouldBe("100 New Road");
    }

    [Fact]
    public async Task UpdateBranchAddress_ExistingAddress_UpdatesAndReturnsOk()
    {
        var branchId = Guid.Empty;
        var addressId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId, Name = "Branch Will Update",
                Code = $"UP-{Guid.NewGuid():N}"[..10]
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();

            var address = new Address { BranchId = branch.Id, AddressLine = "Old Line", City = "Old City" };
            db.Addresses.Add(address);
            await db.SaveChangesAsync();

            var freshAddress = await db.Addresses.AsNoTracking().FirstAsync(a => a.Id == address.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshAddress.xmin);
            branchId = branch.Id;
            addressId = address.Id;
        });

        var request = new UpsertAddressRequest
        {
            Id = branchId,
            IfMatch = ifMatch,
            AddressLine = "New Line",
            City = "New City"
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) = await client.PUTAsync<UpdateBranchAddressEndpoint, UpsertAddressRequest, AddressDto>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.AddressLine.ShouldBe("New Line");
        res.City.ShouldBe("New City");

        var updatedAddress = await ExecuteDbContextAsync(async db =>
                                 await db.Addresses.AsNoTracking().FirstAsync(a => a.Id == addressId));
        updatedAddress.AddressLine.ShouldBe("New Line");
    }

    [Fact]
    public async Task UpdateBranchAddress_ConcurrencyMismatch_ReturnsPreconditionFailed()
    {
        var branchId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId, Name = "Branch Bad Concurrency",
                Code = $"BC-{Guid.NewGuid():N}"[..10]
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();

            var address = new Address { BranchId = branch.Id, AddressLine = "Static Line", City = "Static City" };
            db.Addresses.Add(address);
            await db.SaveChangesAsync();
            branchId = branch.Id;
        });

        var badIfMatch = ConcurrencyTokenHelper.ToHeader(999999);

        var request = new UpsertAddressRequest
        {
            Id = branchId,
            IfMatch = badIfMatch,
            AddressLine = "Conflict Attempt"
        };

        var client = CreateIdempotentClient(badIfMatch);

        var (rsp, _) = await client.PUTAsync<UpdateBranchAddressEndpoint, UpsertAddressRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}