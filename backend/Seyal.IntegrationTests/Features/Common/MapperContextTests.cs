using Seyal.Domain.Enums;
using Seyal.Features.Files.Attachments;
using Seyal.Features.LeaveManagement.Balances;
using Seyal.Features.LeaveManagement.Requests;
using Shouldly;
using Xunit;
using File = Seyal.Domain.Entities.File;

namespace Seyal.IntegrationTests.Features.Common;

public class MapperContextTests
{
    [Fact]
    public async Task SharedRequestMapper_KeepsConcurrentOrganizationAndEmployeeIdentitiesSeparate()
    {
        var mapper = new CreateMyRequestMapper();
        var identities = Enumerable.Range(0, 50)
                                   .Select(_ => (OrganizationId: Guid.NewGuid(), EmployeeId: Guid.NewGuid())).ToArray();
        var request = new CreateMyRequest { StartDate = new(2026, 10, 23), EndDate = new(2026, 10, 24) };

        await Task.WhenAll(
            identities.Select(identity => Task.Run(() =>
            {
                var entity = mapper.ToEntity(request, identity.OrganizationId, identity.EmployeeId);
                entity.OrganizationId.ShouldBe(identity.OrganizationId);
                entity.EmployeeId.ShouldBe(identity.EmployeeId);
                entity.StartDate.ShouldBe(request.StartDate);
                entity.Status.ShouldBe(RequestStatus.Pending);
            })));
    }

    [Fact]
    public void BalanceOverride_UsesTheSameExplicitOrganizationForBalanceAndLedger()
    {
        var mapper = new SetBalanceMapper();
        var organizationId = Guid.NewGuid();
        var request = new SetBalanceRequest { EmployeeId = Guid.NewGuid(), Days = 3 };

        var balance = mapper.ToEntity(request, 3m, organizationId);
        var transaction = mapper.ToTransaction(request, -2, organizationId);

        balance.OrganizationId.ShouldBe(organizationId);
        balance.Balance.ShouldBe(3m);
        transaction.OrganizationId.ShouldBe(organizationId);
        transaction.EmployeeId.ShouldBe(balance.EmployeeId);
        transaction.Change.ShouldBe(-2);
        transaction.Type.ShouldBe(LeaveTransactionType.Debit);
    }

    [Fact]
    public void SharedVerificationMapper_UsesEachCallsActorAndTimestampWithoutHttpContext()
    {
        var mapper = new VerifyDocumentMapper();
        var employeeId = Guid.NewGuid();
        var verifiedAt = new DateTime(2026, 10, 23, 10, 0, 0, DateTimeKind.Utc);
        var first = new File();
        var second = new File();

        mapper.UpdateEntity(new() { Status = VerificationStatus.Verified }, first, employeeId, verifiedAt);
        mapper.UpdateEntity(new() { Status = VerificationStatus.Rejected }, second, null, verifiedAt.AddHours(1));

        first.VerifiedById.ShouldBe(employeeId);
        first.VerifiedAt.ShouldBe(verifiedAt);
        first.VerificationStatus.ShouldBe(VerificationStatus.Verified);
        second.VerifiedById.ShouldBeNull();
        second.VerifiedAt.ShouldBe(verifiedAt.AddHours(1));
        second.VerificationStatus.ShouldBe(VerificationStatus.Rejected);
    }
}