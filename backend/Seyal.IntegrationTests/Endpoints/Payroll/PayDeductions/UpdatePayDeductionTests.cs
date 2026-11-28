using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.Payroll.PayDeductions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.PayDeductions;

public class UpdatePayDeductionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdatePayDeduction_EnforcesVersionAndActiveDayCap()
    {
        var deduction = await ExecuteDbContextAsync(async db =>
        {
            var date = DateOnly.FromDateTime(DateTime.UtcNow);
            var target = new PayDeduction
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = date, Days = 0.25m
            };
            db.PayDeductions.AddRange(
                target,
                new PayDeduction
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = date, Days = 0.5m
                });
            await db.SaveChangesAsync();

            return target;
        });

        var (conflict, _) = await CreateIdempotentClient(deduction)
                                .PATCHAsync<UpdatePayDeductionEndpoint, UpdatePayDeductionRequest, EmptyResponse>(
                                    new() { Id = deduction.Id, Days = 0.75m });
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var (success, updated) = await CreateIdempotentClient(deduction)
                                     .PATCHAsync<UpdatePayDeductionEndpoint, UpdatePayDeductionRequest,
                                         PayDeductionResponse>(
                                         new() { Id = deduction.Id, Days = 0.5m, Reason = "Corrected deduction" });
        success.StatusCode.ShouldBe(HttpStatusCode.OK);
        updated.Days.ShouldBe(0.5m);
        updated.Reason.ShouldBe("Corrected deduction");
        updated.Date.ShouldBe(deduction.Date);
        updated.EmployeeId.ShouldBe(deduction.EmployeeId);
        updated.ConcurrencyToken.ShouldNotBe(deduction.xmin.ToString());

        var (stale, _) = await CreateIdempotentClient(deduction)
                             .PATCHAsync<UpdatePayDeductionEndpoint, UpdatePayDeductionRequest, EmptyResponse>(
                                 new() { Id = deduction.Id, Reason = "Stale edit" });
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}