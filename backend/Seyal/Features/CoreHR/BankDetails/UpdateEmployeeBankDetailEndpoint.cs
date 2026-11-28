using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Employees;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.BankDetails;

public class UpdateEmployeeBankDetailEndpoint(AppDbContext dbContext,
                                              TimeProvider timeProvider,
                                              ICurrentUserService currentUser)
    : Endpoint<UpsertBankDetailRequest, BankDetailDto, UpdateEmployeeBankDetailMapper>
{
    public override void Configure()
    {
        Put("employees/{id}/bank-detail");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(UpsertBankDetailRequest req, CancellationToken ct)
    {
        var employee = await dbContext.Employees
                                      .AuthorizeScope(currentUser, AppPermissions.EmployeesManage)
                                      .FirstOrDefaultAsync(e => e.Id == req.Id, ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var bankDetail = await dbContext.BankDetails
                                        .FirstOrDefaultAsync(b => b.EmployeeId == req.Id && b.EffectiveTo == null, ct);

        var isNew = false;
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        if (bankDetail != null)
        {
            dbContext.RequireVersion<BankDetail>(bankDetail, req.IfMatch);

            // Check if actual values changed
            if (bankDetail.BankName == req.BankName &&
                bankDetail.AccountNumber == req.AccountNumber &&
                bankDetail.BankRoutingCode == req.BankRoutingCode &&
                bankDetail.NationalTaxId == req.NationalTaxId)
            {
                // No changes required
                await Send.OkAsync(Map.FromEntity(bankDetail), ct);

                return;
            }

            await using var trx = await dbContext.Database.BeginTransactionAsync(ct);

            // End-date the old record.
            bankDetail.EffectiveTo = today;
            await dbContext.SaveChangesAsync(ct);

            // Insert the new active temporal record
            var newDetail = Map.ToEntity(req, employee.OrganizationId, today);
            dbContext.BankDetails.Add(newDetail);
            await dbContext.SaveChangesAsync(ct);

            await trx.CommitAsync(ct);
            bankDetail = newDetail; // point to new record for DTO mapping
        }
        else
        {
            bankDetail = Map.ToEntity(req, employee.OrganizationId, today);
            dbContext.BankDetails.Add(bankDetail);
            await dbContext.SaveChangesAsync(ct);
            isNew = true;
        }

        var response = Map.FromEntity(bankDetail);

        if (isNew)
            await Send.CreatedAtAsync<GetEmployeeEndpoint>(new { id = req.Id }, response, cancellation: ct);
        else
            await Send.OkAsync(response, ct);
    }
}

public sealed class UpdateEmployeeBankDetailMapper : Mapper<UpsertBankDetailRequest, BankDetailDto, BankDetail>
{
    public BankDetail ToEntity(UpsertBankDetailRequest r, Guid organizationId, DateOnly today)
        => new()
        {
            OrganizationId = organizationId,
            EmployeeId = r.Id,
            BankName = r.BankName,
            AccountNumber = r.AccountNumber,
            BankRoutingCode = r.BankRoutingCode,
            NationalTaxId = r.NationalTaxId,
            EffectiveFrom = today
        };

    public override BankDetailDto FromEntity(BankDetail b)
        => new()
        {
            DeletedAt = b.DeletedAt,
            BankName = b.BankName,
            AccountNumber = b.AccountNumber,
            BankRoutingCode = b.BankRoutingCode,
            NationalTaxId = b.NationalTaxId,
            ConcurrencyToken = b.xmin.ToString()
        };
}