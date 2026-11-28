using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Common;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Features.Common;
using Seyal.Features.Payroll.SalaryRevisions;
using Seyal.Features.Payroll.TaxDeclarations;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.BranchScoping;

public class PayrollSelfApprovalTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData("claim", false, false), InlineData("claim", true, false),
     InlineData("tax", false, false), InlineData("tax", true, false),
     InlineData("tax", false, true), InlineData("tax", true, true), InlineData("salary", false, false),
     InlineData("salary", true, false), InlineData("salary", false, true), InlineData("salary", true, true)]
    public async Task Approval_SelfRequiresGlobalWorkflowAuthority(string workflow, bool global, bool batch)
    {
        if (workflow == "claim")
            _ = await CreateApproverClientAsync();
        var permission = workflow switch
        {
            "claim" => AppPermissions.ReimbursementsApprove,
            "tax" => AppPermissions.TaxDeclarationsApprove,
            _ => AppPermissions.PayrollApprove
        };
        var seeded = await ExecuteDbContextAsync(async db =>
        {
            var otherUser = new User
            {
                OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
                Email = $"{Guid.NewGuid()}@test.com"
            };
            var otherEmployee = new Employee
            {
                OrganizationId = DefaultOrganizationId,
                User = otherUser,
                JoinedAt = new(2010, 1, 1),
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = new(2010, 1, 1),
                        BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(otherEmployee);
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Travel", MaxLimit = 10000m,
                Status = ComponentStatus.Active
            };
            db.ReimbursementComponents.Add(component);
            var ids = new[] { DefaultEmployeeId, otherEmployee.Id };
            var claims = ids.Select(id => new ReimbursementClaim
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = id, ReimbursementComponentId = component.Id,
                ClaimDate = new(2025, 1, 1), ClaimNumber = Guid.NewGuid().ToString(), ClaimedAmount = 100m,
                Status = RequestStatus.Pending
            }).ToArray();
            var taxes = ids.Select(id => new InvestmentDeclaration
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = id,
                FiscalPeriod = FiscalPeriod.FromIndianFiscalYear(2025),
                TaxRegime = TaxRegime.India_Old_2026, Status = InvestmentDeclarationStatus.Submitted,
                Items =
                [
                    new()
                    {
                        SectionCategory = SectionCategory.Section80C, InvestmentType = InvestmentType.Lic,
                        DeclaredAmount = 100m
                    }
                ]
            }).ToArray();
            var revisions = ids.Select(id => new SalaryRevision
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = id, EffectiveFrom = new(2025, 1, 1),
                PayoutMonth = new(2025, 1, 31), RevisedCtc = 100000m, RevisionStatus = RevisionStatus.Pending
            }).ToArray();
            db.ReimbursementClaims.AddRange(claims);
            db.InvestmentDeclarations.AddRange(taxes);
            db.SalaryRevisions.AddRange(revisions);
            await db.SaveChangesAsync();

            return workflow switch
            {
                "claim" => claims.Select(e => (e.Id, Token: ConcurrencyTokenHelper.ToHeader(e.xmin))).ToArray(),
                "tax" => taxes.Select(e => (e.Id, Token: ConcurrencyTokenHelper.ToHeader(e.xmin))).ToArray(),
                _ => revisions.Select(e => (e.Id, Token: ConcurrencyTokenHelper.ToHeader(e.xmin))).ToArray()
            };
        });

        if (workflow == "claim")
        {
            for (var index = 0; index < seeded.Length; index++)
            {
                seeded[index] = (seeded[index].Id,
                                 ConcurrencyTokenHelper.ToHeader(
                                     await GetConcurrencyTokenAsync<ReimbursementClaim>(seeded[index].Id)));
            }
        }
        var client = CreateIdempotentClient(seeded[0].Token);
        client.DefaultRequestHeaders.Add("X-Test-Permissions", permission);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(new[] { new PermissionScopeClaim(permission, global, [DefaultBranchId]) }));
        HttpResponseMessage response;
        BatchOperationResponse? result = null;

        if (batch)
        {
            (response, result) = workflow switch
            {
                "tax" => await client
                             .POSTAsync<BatchApproveTaxDeclarationEndpoint, BatchApproveTaxDeclarationRequest,
                                 BatchOperationResponse>(
                                 new()
                                 {
                                     Items = seeded.Select(e => new BatchApproveTaxDeclarationItem
                                         { Id = e.Id, IfMatch = e.Token }).ToList()
                                 }),
                _ => await client
                         .POSTAsync<BatchApproveSalaryRevisionEndpoint, BatchApproveSalaryRevisionRequest,
                             BatchOperationResponse>(
                             new()
                             {
                                 Items = seeded.Select(e => new BatchApproveSalaryRevisionItem
                                     { Id = e.Id, IfMatch = e.Token }).ToList()
                             })
            };
            response.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
            result.Successful.Count.ShouldBe(global ? 2 : 1);
            result.Failed.Count.ShouldBe(global ? 0 : 1);

            if (!global)
            {
                result.Failed.Single().Index.ShouldBe(0);
                result.Failed.Single().Status.ShouldBe(403);
            }
            result.Successful.ShouldContain(e => e.Index == 1);
        }
        else
        {
            if (workflow == "claim")
            {
                response = (await client.ReviewAsync<EmptyResponse>(
                                this,
                                ApprovalRequestType.ReimbursementClaim,
                                ApprovalDecision.Approve,
                                false,
                                new() { Id = seeded[0].Id, IfMatch = seeded[0].Token, ApprovedAmount = 100m }))
                    .Response;
            }
            else
            {
                (response, _) = workflow switch
                {
                    "tax" => await client
                                 .POSTAsync<ApproveTaxDeclarationEndpoint, ApproveTaxDeclarationRequest, EmptyResponse>(
                                     new() { Id = seeded[0].Id, IfMatch = seeded[0].Token }),
                    _ => await client
                             .POSTAsync<ApproveSalaryRevisionEndpoint, ApproveSalaryRevisionRequest, EmptyResponse>(
                                 new() { Id = seeded[0].Id, IfMatch = seeded[0].Token })
                };
            }
            response.StatusCode.ShouldBe(
                workflow == "claim" ? HttpStatusCode.Forbidden : global ? HttpStatusCode.OK : HttpStatusCode.Forbidden);
        }
        await ExecuteDbContextAsync(async db =>
        {
            if (workflow == "claim")
            {
                var claim = await db.ReimbursementClaims.AsNoTracking().SingleAsync(e => e.Id == seeded[0].Id);
                claim.Status.ShouldBe(RequestStatus.Pending);
                (await db.ReimbursementBalances.AsNoTracking().Where(e => e.EmployeeId == DefaultEmployeeId)
                         .SumAsync(e => e.ClaimedSoFar)).ShouldBe(0m);
            }
            else if (workflow == "tax")
            {
                var tax = await db.InvestmentDeclarations.AsNoTracking().Include(e => e.Items)
                                  .SingleAsync(e => e.Id == seeded[0].Id);
                tax.Status.ShouldBe(
                    global ? InvestmentDeclarationStatus.Reviewed : InvestmentDeclarationStatus.Submitted);
                tax.Items.Single().ApprovedAmount.ShouldBe(global ? 100m : 0m);
                tax.ReviewedById.ShouldBe(global ? DefaultEmployeeId : null);
            }
            else
            {
                (await db.SalaryRevisions.AsNoTracking().SingleAsync(e => e.Id == seeded[0].Id)).RevisionStatus
                    .ShouldBe(global ? RevisionStatus.Approved : RevisionStatus.Pending);
                (await db.Salaries.CountAsync(e => e.EmployeeId == DefaultEmployeeId)).ShouldBe(global ? 1 : 0);
            }
        });
    }
}