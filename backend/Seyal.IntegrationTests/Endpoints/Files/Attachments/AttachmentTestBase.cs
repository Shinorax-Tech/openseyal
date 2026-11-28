using System.Text.Json;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using File = Seyal.Domain.Entities.File;

namespace Seyal.IntegrationTests.Endpoints.Files.Attachments;

public abstract class AttachmentTestBase(SeyalAppFixture app) : SeyalTestBase(app)
{
    protected static readonly FilePurpose[] EmployeePurposes =
    [
        FilePurpose.Contract, FilePurpose.IdProof, FilePurpose.Document, FilePurpose.AddressProof,
        FilePurpose.EducationalCertificate, FilePurpose.ExperienceLetter, FilePurpose.OfferLetter, FilePurpose.Other
    ];

    protected HttpClient CreateDocumentScopeClient(string permission, bool directReports = true)
        => CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", permission);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                    {
                        new PermissionScopeClaim(permission, false, [], AllowsDirectReportsOnly: directReports)
                    }));
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

    protected async Task<List<(File File, bool Visible)>> SeedDocumentVisibilityAsync()
    {
        var cases = new List<(File File, bool Visible)>();
        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Report branch", Code = "REPORT" };
            db.Branches.Add(branch);

            Employee AddEmployee(Guid? supervisor)
            {
                var user = new User
                {
                    OrganizationId = DefaultOrganizationId, ClerkId = $"c_{Guid.NewGuid():N}",
                    Email = $"{Guid.NewGuid():N}@test.com"
                };
                var employee = new Employee
                {
                    OrganizationId = DefaultOrganizationId,
                    User = user,
                    Status = EmployeeStatus.Active,
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = branch.Id
                        }
                    ]
                };
                if (supervisor.HasValue)
                    employee.Supervisors.Add(
                        new() { OrganizationId = DefaultOrganizationId, SupervisorId = supervisor.Value });
                db.Employees.Add(employee);

                return employee;
            }

            var report = AddEmployee(DefaultEmployeeId);
            var indirect = AddEmployee(report.Id);
            var unrelated = AddEmployee(null);
            await db.SaveChangesAsync();

            void Add(Guid? subject,
                     FilePurpose purpose,
                     VerificationStatus status,
                     bool visible,
                     bool deleted = false,
                     Guid? uploader = null)
            {
                var file = new File
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = subject, UploadedById = uploader ?? report.Id,
                    BranchId = branch.Id, BranchName = branch.Name, Name = $"{Guid.NewGuid():N}.pdf",
                    Purpose = purpose, VerificationStatus = status, ObjectKey = $"document-{Guid.NewGuid():N}",
                    DeletedAt = deleted ? DateTime.UnixEpoch : null
                };
                db.Files.Add(file);
                cases.Add((file, visible));
            }

            foreach (var purpose in EmployeePurposes)
                Add(report.Id, purpose, VerificationStatus.Verified, true);
            Add(report.Id, FilePurpose.Document, VerificationStatus.Unverified, false);
            Add(report.Id, FilePurpose.Document, VerificationStatus.Rejected, false);
            foreach (var purpose in new[]
                     {
                         FilePurpose.LeaveProof, FilePurpose.ReimbursementProof, FilePurpose.Payslip,
                         FilePurpose.TaxProof
                     })
                Add(report.Id, purpose, VerificationStatus.Verified, false);
            Add(indirect.Id, FilePurpose.Document, VerificationStatus.Verified, false);
            Add(unrelated.Id, FilePurpose.Document, VerificationStatus.Verified, false);
            Add(null, FilePurpose.Document, VerificationStatus.Verified, false);
            Add(report.Id, FilePurpose.Document, VerificationStatus.Verified, false, true);
            Add(
                DefaultEmployeeId,
                FilePurpose.Document,
                VerificationStatus.Unverified,
                true,
                uploader: DefaultEmployeeId);
            await db.SaveChangesAsync();
        });

        return cases;
    }
}