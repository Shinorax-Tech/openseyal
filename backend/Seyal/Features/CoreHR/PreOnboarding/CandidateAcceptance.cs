using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;

namespace Seyal.Features.CoreHR.PreOnboarding;

// Invoked inside the existing bootstrap/webhook transaction, after invitation locking.
public static class CandidateAcceptance
{
    public static bool IsPendingDispatch(string token)
        => token == "dispatch-pending" || token.StartsWith("dispatch-pending:", StringComparison.Ordinal);

    public static async Task<bool> ValidAsync(AppDbContext db, Invitation invitation, CancellationToken ct)
    {
        if (IsPendingDispatch(invitation.Token))
            return false;

        var c = await db.CandidateOnboardings.SingleOrDefaultAsync(x => x.InvitationId == invitation.Id, ct);

        if (c == null)
            return true; // Ordinary invitations retain their existing behavior.
        if (c.Status != CandidateStatus.Onboarded ||
            c.ConversionStatus != ConversionStatus.Completed ||
            c.Handoff == null ||
            c.ConvertedEmployeeId.HasValue)
            return false;

        var fileIds = c.Handoff.VerifiedFileIds;

        if (await db.Files.CountAsync(
                x => fileIds.Contains(x.Id) &&
                     x.UploadedByCandidateId == c.Id &&
                     x.EmployeeId == null &&
                     x.VerificationStatus == VerificationStatus.Verified,
                ct) !=
            fileIds.Count)
            return false;

        return true;
    }

    private static async Task<bool> CanCreateSalaryAsync(AppDbContext db, CandidateOnboarding c, CancellationToken ct)
    {
        var earnings = c.Handoff!.Salary.Lines.Where(x => x.Category == "Earning").ToArray();

        if (earnings.Length == 0 ||
            earnings.Any(x => !x.ComponentId.HasValue))
            return false;

        var earningIds = earnings.Select(x => x.ComponentId!.Value).ToArray();
        var deductionIds = c.Handoff.Salary.Lines.Where(x => x.Category == "Deduction" && x.ComponentId.HasValue)
                            .Select(x => x.ComponentId!.Value).ToArray();

        return await db.EarningComponents.CountAsync(
                   x => earningIds.Contains(x.Id) && x.Status == ComponentStatus.Active,
                   ct) ==
               earningIds.Length &&
               await db.DeductionComponents.CountAsync(
                   x => deductionIds.Contains(x.Id) && x.Status == ComponentStatus.Active,
                   ct) ==
               deductionIds.Length;
    }

    public static async Task ApplyAsync(AppDbContext db, Employee employee, Invitation invitation, CancellationToken ct)
    {
        var c = await db.CandidateOnboardings.SingleOrDefaultAsync(x => x.InvitationId == invitation.Id, ct);

        if (c?.Handoff == null)
            return;

        var details = c.Handoff.Details;
        employee.DateOfBirth = details.DateOfBirth;
        employee.Gender = details.Gender;
        employee.MaritalStatus = details.MaritalStatus;
        employee.EmergencyContactName = details.EmergencyContactName;
        employee.EmergencyContactPhone = details.EmergencyContactPhone;
        employee.Contact = new()
            { OrganizationId = c.OrganizationId, EmployeeId = employee.Id, Phone = c.Phone, Email = c.Email };
        employee.Address = new()
        {
            EmployeeId = employee.Id, AddressLine = details.Street, City = details.City, State = details.State,
            Zip = details.PostalCode, Country = details.Country
        };
        employee.BankDetails.Add(
            new()
            {
                OrganizationId = c.OrganizationId, EmployeeId = employee.Id, BankName = details.BankName,
                AccountNumber = details.AccountNumber, BankRoutingCode = details.BankRoutingCode,
                NationalTaxId = details.NationalTaxId, EffectiveFrom = employee.JoinedAt
            });
        if (await CanCreateSalaryAsync(db, c, ct))
            AddSalary(employee, c);

        foreach (var file in await db.Files
                                     .Where(x => c.Handoff.VerifiedFileIds.Contains(x.Id) &&
                                                 x.UploadedByCandidateId == c.Id).ToListAsync(ct))
            file.EmployeeId = employee.Id;
        c.ConvertedEmployeeId = employee.Id;
    }

    private static void AddSalary(Employee employee, CandidateOnboarding c)
    {
        var salary = new Salary
        {
            OrganizationId = c.OrganizationId, EmployeeId = employee.Id, Employee = employee,
            AnnualCtc = c.Handoff!.Salary.AnnualCtc, EffectiveFrom = employee.JoinedAt
        };

        // Use fixed evaluated monthly values to preserve the accepted offer even when formulas later change.
        foreach (var line in c.Handoff.Salary.Lines.Where(x => x.ComponentId.HasValue))
        {
            if (line.Category == "Earning")
            {
                salary.Earnings.Add(
                    new()
                    {
                        OrganizationId = c.OrganizationId, EarningComponentId = line.ComponentId!.Value,
                        CalculationType = ComponentValueType.FlatAmount, Value = line.Monthly
                    });
            }

            if (line.Category == "Deduction")
            {
                salary.Deductions.Add(
                    new()
                    {
                        OrganizationId = c.OrganizationId, DeductionComponentId = line.ComponentId!.Value,
                        Value = line.Monthly
                    });
            }
        }
        employee.Salaries.Add(salary);
    }
}