using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common.Lookups;
using Seyal.Features.Payroll.Components.Reimbursements;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.ReimbursementClaims;

public class GetMyReimbursementComponentOptionsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(null, 2), InlineData(false, 1), InlineData(true, 1)]
    public async Task EmployeeWithoutPayrollPermissions_CanFilterActiveClaimTypes(bool? isFbpComponent, int count)
    {
        var id = await ExecuteDbContextAsync(async db =>
        {
            var active = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Travel", Status = ComponentStatus.Active
            };
            db.ReimbursementComponents.AddRange(
                active,
                new() { OrganizationId = DefaultOrganizationId, DisplayName = "Fuel", IsFbpComponent = true },
                new()
                {
                    OrganizationId = DefaultOrganizationId, DisplayName = "Inactive", IsFbpComponent = true,
                    Status = ComponentStatus.Inactive
                },
                new()
                {
                    OrganizationId = DefaultOrganizationId, DisplayName = "Archived", Status = ComponentStatus.Active,
                    IsFbpComponent = true, DeletedAt = DateTime.UtcNow
                });
            await db.SaveChangesAsync();

            return active.Id;
        });

        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var (picker, result) = await client
                                   .GETAsync<GetMyReimbursementComponentOptionsEndpoint,
                                       GetMyReimbursementComponentOptionsRequest,
                                       Paging<LookupOption>>(
                                       new() { Page = 1, PageSize = 20, IsFbpComponent = isFbpComponent });

        picker.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.Count.ShouldBe(count);
        result.Data.Select(option => option.Name).ShouldBe(
            isFbpComponent switch
            {
                true => new[] { "Fuel" },
                false => new[] { "Travel" },
                null => new[] { "Fuel", "Travel" }
            });
        if (isFbpComponent != true)
            result.Data.Single(option => option.Name == "Travel").Id.ShouldBe(id);

        var (catalog, _) = await client
                               .GETAsync<GetReimbursementComponentsEndpoint, GetReimbursementComponentsRequest,
                                   EmptyResponse>(new());
        catalog.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}