using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Approvals;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Approvals;

public class GetApprovalConfigurationTests(SeyalAppFixture app) : ApprovalConfigurationTestBase(app)
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task OrganizationDefaultCapabilities_AgreeWithUpdateAndDeleteAuthorization(bool global)
    {
        var rule = new ApprovalConfiguration { OrganizationId = DefaultOrganizationId };
        await ExecuteDbContextAsync(async db =>
        {
            db.ApprovalConfigurations.Add(rule);
            await db.SaveChangesAsync();
        });
        var client = global ? CreateIdempotentClient() : ScopedClient([DefaultBranchId], mutation: true);
        var (rsp, response) =
            await client
                .GETAsync<GetApprovalConfigurationEndpoint, ApprovalConfigurationIdRequest,
                    ApprovalConfigurationResponse>(new() { Id = rule.Id });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.CanEdit.ShouldBe(global);
        response.CanDelete.ShouldBe(global);
        response.EditDenialReason.ShouldBe(
            global ? null : ApprovalConfigurationDenialCode.OrganizationDefaultRequiresGlobalApprovalsManage);
        response.DeleteDenialReason.ShouldBe(response.EditDenialReason);
        var (edit, updated) =
            await client
                .PATCHAsync<UpdateApprovalConfigurationEndpoint, UpdateApprovalConfigurationRequest,
                    ApprovalConfigurationResponse>(
                    new()
                    {
                        Id = rule.Id, IfMatch = ConcurrencyTokenHelper.ToHeader(response.ConcurrencyToken),
                        RequestType = rule.RequestType
                    });
        edit.StatusCode.ShouldBe(global ? HttpStatusCode.OK : HttpStatusCode.Forbidden);

        if (global)
        {
            updated.CanEdit.ShouldBeTrue();
            updated.CanDelete.ShouldBeTrue();
            updated.EditDenialReason.ShouldBeNull();
            updated.DeleteDenialReason.ShouldBeNull();
        }
        client.DefaultRequestHeaders.Remove("Idempotency-Key");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        var (delete, _) =
            await client
                .DELETEAsync<DeleteApprovalConfigurationEndpoint, DeleteApprovalConfigurationRequest, EmptyResponse>(
                    new()
                    {
                        Id = rule.Id,
                        IfMatch = ConcurrencyTokenHelper.ToHeader(
                            global ? updated.ConcurrencyToken : response.ConcurrencyToken)
                    });
        delete.StatusCode.ShouldBe(global ? HttpStatusCode.NoContent : HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task DirectReportRule_AdvertisesAndAllowsEditAndDelete_WithoutEmployeeRead()
    {
        var subject = await SeedSubjectAsync(true);
        var rule = new ApprovalConfiguration
            { OrganizationId = DefaultOrganizationId, EmployeeId = subject.Employee.Id };
        await ExecuteDbContextAsync(async db =>
        {
            db.ApprovalConfigurations.Add(rule);
            await db.SaveChangesAsync();
        });
        var client = ScopedClient([], reports: true, mutation: true);
        var (_, response) =
            await client
                .GETAsync<GetApprovalConfigurationEndpoint, ApprovalConfigurationIdRequest,
                    ApprovalConfigurationResponse>(new() { Id = rule.Id });
        response.CanEdit.ShouldBeTrue();
        response.CanDelete.ShouldBeTrue();
        var (edit, updated) =
            await client
                .PATCHAsync<UpdateApprovalConfigurationEndpoint, UpdateApprovalConfigurationRequest,
                    ApprovalConfigurationResponse>(
                    new()
                    {
                        Id = rule.Id, EmployeeId = rule.EmployeeId,
                        IfMatch = ConcurrencyTokenHelper.ToHeader(response.ConcurrencyToken), RequireSupervisors = false
                    });
        edit.StatusCode.ShouldBe(HttpStatusCode.OK);
        updated.CanEdit.ShouldBeTrue();
        updated.CanDelete.ShouldBeTrue();
        updated.EditDenialReason.ShouldBeNull();
        updated.DeleteDenialReason.ShouldBeNull();
        client.DefaultRequestHeaders.Remove("Idempotency-Key");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        var (delete, _) =
            await client
                .DELETEAsync<DeleteApprovalConfigurationEndpoint, DeleteApprovalConfigurationRequest, EmptyResponse>(
                    new()
                        { Id = rule.Id, IfMatch = ConcurrencyTokenHelper.ToHeader(updated.ConcurrencyToken) });
        delete.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }
}