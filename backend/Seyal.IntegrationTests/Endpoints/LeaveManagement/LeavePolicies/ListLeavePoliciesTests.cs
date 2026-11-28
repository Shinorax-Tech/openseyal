using System.Text.Json;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;
using Seyal.Features.Common.Schema;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.LeavePolicies;

public class ListLeavePoliciesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public void LeavePolicySchema_OffersOnlyFixedPolicyTypes()
    {
        var schema = JsonSerializer.SerializeToElement(SchemaRegistry.AllSchemas["LeavePolicies"]);
        var options = schema.GetProperty("Fields").GetProperty("type").GetProperty("Options");
        options.EnumerateArray().Select(option => option.GetProperty("Value").GetString())
               .ShouldBe(["Sick", "Casual", "Parental", "Flexible", "Unpaid", "OptionalHoliday", "CompOff"]);
    }

    [Fact]
    public async Task ListLeavePolicies_ReturnsPaginatedResults()
    {
        // Arrange
        await ExecuteDbContextAsync(async db =>
        {
            var policy1 = new LeavePolicy
            {
                OrganizationId = DefaultOrganizationId,
                Type = LeavePolicyType.Casual,
                AccrualRate = 1.0m,
                Frequency = AccrualFrequency.Monthly,
                MaxBalance = 20,
                MaxCarryForward = 5,
                ResetMonth = 1
            };
            var policy2 = new LeavePolicy
            {
                OrganizationId = DefaultOrganizationId,
                Type = LeavePolicyType.Sick,
                AccrualRate = 1.0m,
                Frequency = AccrualFrequency.Monthly,
                MaxBalance = 20,
                MaxCarryForward = 5,
                ResetMonth = 1
            };
            db.LeavePolicies.AddRange(policy1, policy2);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        // Act
        var req = new ListLeavePoliciesRequest { Page = 1, PageSize = 10 };
        var (rsp, res) =
            await client
                .GETAsync<ListLeavePoliciesEndpoint, ListLeavePoliciesRequest, Paging<LeavePolicyResponse>>(req);

        // Assert
        rsp.IsSuccessStatusCode.ShouldBeTrue();
        res.ShouldNotBeNull();
        res!.Count.ShouldBeGreaterThanOrEqualTo(2);
        res.Data.ShouldContain(p => p.Type == LeavePolicyType.Casual);
        res.Data.ShouldContain(p => p.Type == LeavePolicyType.Sick);
    }
}