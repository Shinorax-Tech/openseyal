using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.SalaryRevisions;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.SalaryRevisions;

public class GetSalaryRevisionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(false, true), InlineData(true, true), InlineData(true, false)]
    public async Task GetSalaryRevision_ListAndDetail_RespectApprovalScope(bool approvalOnly, bool inScope)
    {
        var revisionId = Guid.Empty;
        var componentId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var component = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = $"Basic_{Guid.NewGuid():N}",
                EarningType = EarningType.Basic, Status = ComponentStatus.Active
            };
            db.EarningComponents.Add(component);

            var revision = new SalaryRevision
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = new(2025, 6, 1), PayoutMonth = new(2025, 6, 30),
                PreviousCtc = 100000m, RevisedCtc = 125000m, ChangeInPercentage = 25m,
                RevisionStatus = RevisionStatus.Pending,
                Components =
                [
                    new()
                    {
                        ComponentId = component.Id, ComponentType = PayslipLineItemType.Earning,
                        CalculationType = ComponentValueType.FlatAmount, Value = 50000m
                    }
                ]
            };
            db.SalaryRevisions.Add(revision);
            await db.SaveChangesAsync();

            revisionId = revision.Id;
            componentId = component.Id;
        });

        var client = CreateClient();

        if (approvalOnly)
        {
            client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.PayrollApprove);
            client.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                    {
                        new PermissionScopeClaim(
                            AppPermissions.PayrollApprove,
                            false,
                            [inScope ? DefaultBranchId : Guid.NewGuid()])
                    }));
        }
        var (rsp, res) =
            await client.GETAsync<GetSalaryRevisionEndpoint, GetSalaryRevisionRequest, SalaryRevisionResponse>(
                new() { Id = revisionId });

        var (listRsp, list) = await client
                                  .GETAsync<GetSalaryRevisionsEndpoint, GetSalaryRevisionsRequest,
                                      Paging<SalaryRevisionResponse>>(
                                      new()
                                      {
                                          Filter = $"Id={revisionId},RevisedCtc=125000", OrderBy = "EffectiveFrom desc",
                                          PageSize = 1
                                      });
        listRsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        if (!inScope)
        {
            rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            list.Count.ShouldBe(0);

            return;
        }

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(revisionId);
        res.EmployeeId.ShouldBe(DefaultEmployeeId);
        res.PreviousCtc.ShouldBe(100000m);
        res.RevisedCtc.ShouldBe(125000m);
        res.ChangeInPercentage.ShouldBe(25m);
        res.RevisionStatus.ShouldBe(RevisionStatus.Pending);
        res.Components.Count.ShouldBe(1);
        res.Components.First().ComponentId.ShouldBe(componentId);

        list.Count.ShouldBe(1);
        JsonSerializer.Serialize(list.Data.Single()).ShouldBe(JsonSerializer.Serialize(res));
    }

    [Fact]
    public async Task GetSalaryRevision_DeletedRecord_RequiresOptIn()
    {
        var id = await ExecuteDbContextAsync(async db =>
        {
            var deleted = new SalaryRevision
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = new(2025, 6, 1), PayoutMonth = new(2025, 6, 30),
                DeletedAt = DateTime.UtcNow
            };
            db.SalaryRevisions.Add(deleted);
            await db.SaveChangesAsync();

            return deleted.Id;
        });

        var client = CreateClient();
        var (hidden, _) =
            await client
                .GETAsync<GetSalaryRevisionEndpoint, GetSalaryRevisionRequest, EmptyResponse>(new() { Id = id });
        hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var (visible, revision) = await client
                                      .GETAsync<GetSalaryRevisionEndpoint, GetSalaryRevisionRequest,
                                          SalaryRevisionResponse>(new() { Id = id, IncludeDeleted = true });
        visible.StatusCode.ShouldBe(HttpStatusCode.OK);
        revision.Id.ShouldBe(id);
        revision.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task GetSalaryRevision_InvalidId_ReturnsNotFound()
    {
        var client = CreateClient();
        var (rsp, _) =
            await client.GETAsync<GetSalaryRevisionEndpoint, GetSalaryRevisionRequest, EmptyResponse>(
                new() { Id = Guid.NewGuid() });

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}