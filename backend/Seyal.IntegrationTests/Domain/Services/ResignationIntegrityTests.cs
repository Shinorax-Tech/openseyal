using Seyal.Domain.Common;
using Seyal.IntegrationTests.Endpoints.CoreHR.Resignations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services;

public class ResignationIntegrityTests(SeyalAppFixture app) : ResignationTestBase(app)
{
    [Fact]
    public async Task SaveChanges_LeaveBeyondApprovedExit_ReturnsConflict()
    {
        await ApproveAsync(await SubmitAsync(10));
        await ExecuteDbContextAsync(async db =>
        {
            db.LeaveRequests.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    StartDate = Today.AddDays(15), EndDate = Today.AddDays(15), TotalDays = 1
                });
            var ex = await Should.ThrowAsync<ApiException>(() => db.SaveChangesAsync());
            ex.StatusCode.ShouldBe(409);
        });
    }
}