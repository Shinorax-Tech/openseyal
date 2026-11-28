using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Employees;
using Seyal.IntegrationTests.Endpoints.CoreHR.Resignations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Employees;

public class TerminateEmployeeResignationTests(SeyalAppFixture app) : ResignationTestBase(app)
{
    [Fact]
    public async Task TerminateEmployee_WithActiveResignation_ReturnsConflictWithoutChangingExit()
    {
        await SubmitAsync();
        var employee = (await FindEntityAsync<Employee>(DefaultEmployeeId))!;
        var (response, _) = await CreateIdempotentClient(employee.xmin.ToString())
                                .POSTAsync<TerminateEmployeeEndpoint, TerminateEmployeeRequest, EmptyResponse>(
                                    new()
                                    {
                                        Id = employee.Id, LastWorkingDay = Today.AddDays(5),
                                        SeparationType = SeparationType.Termination,
                                        Reason = "Conflicting administrative exit"
                                    });
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await FindEntityAsync<Employee>(DefaultEmployeeId))!.ExitDate.ShouldBeNull();
    }
}