using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Data;

public class AuditLogRedactionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task AuditLogs_RedactOrganizationTaxIdentifier_InDiff()
    {
        await ExecuteDbContextAsync(async db =>
        {
            const string original = "27ABCDE1234F1Z5";
            const string replacement = "27FGHIJ5678K1Z5";
            var ct = TestContext.Current.CancellationToken;
            var organization = await db.Organizations.SingleAsync(o => o.Id == DefaultOrganizationId, ct);
            organization.GstNumber = original;
            await db.SaveChangesAsync(ct);

            db.AuditUserId = DefaultUserId;
            organization.GstNumber = replacement;
            await db.SaveChangesAsync(ct);

            var entityId = organization.Id.ToString();
            var log = await db.AuditLogs.AsNoTracking()
                              .SingleAsync(a => a.EntityId == entityId && a.EntityType == nameof(Organization), ct);
            log.ActionType.ShouldBe(AuditActionType.Updated);
            AssertRedacted(log, [nameof(Organization.GstNumber)], [original, replacement]);
        });
    }

    [Fact]
    public async Task AuditLogs_RedactEmergencyContacts_InSnapshotAndDiff()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.AuditUserId = DefaultUserId;
            var user = new User
            {
                ClerkId = $"audit_{Guid.NewGuid():N}", Email = $"audit_{Guid.NewGuid():N}@seyal.com",
                FirstName = "Audit", LastName = "Test", OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);
            const string originalName = "Private Contact";
            const string originalPhone = "9876543210";
            const string replacementName = "Updated Contact";
            const string replacementPhone = "9876543211";
            var employee = new Employee
            {
                OrganizationId = DefaultOrganizationId, User = user, JoinedAt = new(2026, 1, 1),
                EmergencyContactName = originalName, EmergencyContactPhone = originalPhone
            };
            db.Employees.Add(employee);
            var ct = TestContext.Current.CancellationToken;
            await db.SaveChangesAsync(ct);

            employee.EmergencyContactName = replacementName;
            employee.EmergencyContactPhone = replacementPhone;
            await db.SaveChangesAsync(ct);

            var entityId = employee.Id.ToString();
            var logs = await db.AuditLogs.AsNoTracking()
                               .Where(a => a.EntityId == entityId && a.EntityType == nameof(Employee))
                               .ToListAsync(ct);
            logs.Count.ShouldBe(2);
            logs.ShouldContain(a => a.ActionType == AuditActionType.Created);
            logs.ShouldContain(a => a.ActionType == AuditActionType.Updated);

            foreach (var log in logs)
            {
                AssertRedacted(
                    log,
                    [nameof(Employee.EmergencyContactName), nameof(Employee.EmergencyContactPhone)],
                    [originalName, originalPhone, replacementName, replacementPhone]);
            }
        });
    }

    private static void AssertRedacted(AuditLog log, string[] fields, string[] sensitiveValues)
    {
        log.Changes.ShouldNotBeNull();
        using var changes = JsonDocument.Parse(log.Changes);
        foreach (var field in fields)
            changes.RootElement.GetProperty(field).GetString().ShouldBe("[REDACTED]");
        foreach (var value in sensitiveValues)
            log.Changes.ShouldNotContain(value);
    }
}