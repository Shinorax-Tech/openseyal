using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services.Approvals;

public class ApprovalConfigurationModelTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task SharedRequestBasePreservesIndependentTablesAndEmployeeAuditRelationships()
    {
        await ExecuteDbContextAsync(db =>
        {
            db.Model.FindEntityType(typeof(ApprovalRequestBase)).ShouldBeNull();
            Type[] requests =
            [
                typeof(LeaveRequest), typeof(WfhRequest), typeof(AttendanceRegularizationRequest),
                typeof(ReimbursementClaim), typeof(ResignationRequest)
            ];
            var tables = new HashSet<string>();

            foreach (var type in requests)
            {
                var entity = db.Model.FindEntityType(type)!;
                entity.BaseType.ShouldBeNull();
                tables.Add(entity.GetTableName()!);
                entity.FindProperty("xmin")!.IsConcurrencyToken.ShouldBeTrue();

                foreach (var navigation in new[] { "ApprovedBy", "RejectedBy" })
                {
                    var fk = entity.FindNavigation(navigation)!.ForeignKey;
                    fk.DeleteBehavior.ShouldBe(DeleteBehavior.Restrict);
                    fk.Properties.Select(p => p.Name).ShouldBe([navigation + "Id"]);
                    fk.PrincipalEntityType.ClrType.ShouldBe(typeof(Employee));
                    fk.PrincipalKey.Properties.Select(p => p.Name).ShouldBe([nameof(Employee.Id)]);
                }
                entity.FindNavigation("ApprovalRounds")!.TargetEntityType.ClrType.ShouldBe(typeof(ApprovalRound));
                var status = entity.FindProperty("Status")!;
                status.ClrType.ShouldBe(
                    type == typeof(ResignationRequest)
                        ? typeof(ResignationStatus)
                        : typeof(RequestStatus));
                status.GetTypeMapping().Converter!.ProviderClrType.ShouldBe(typeof(string));
            }
            tables.Count.ShouldBe(5);

            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task JsonSnapshotHasNoStringLengthLimitInTheModel()
    {
        await ExecuteDbContextAsync(db =>
        {
            db.Model.FindEntityType(typeof(ApprovalRound))!.FindProperty(nameof(ApprovalRound.ConfigurationSnapshot))!
              .GetMaxLength()
              .ShouldBeNull();

            return Task.CompletedTask;
        });
    }
}