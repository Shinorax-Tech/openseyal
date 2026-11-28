using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.BankDetails;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Identity.Profile;

public class UpdateMeBankDetailEndpoint(AppDbContext dbContext,
                                        ICurrentUserService currentUser,
                                        TimeProvider timeProvider)
    : Endpoint<UpsertBankDetailRequest, BankDetailDto, UpdateMeBankDetailMapper>
{
    public override void Configure()
    {
        Put("me/bank-detail");
        Group<IdentityGroup>();
    }

    public override async Task HandleAsync(UpsertBankDetailRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null || currentUser.OrganizationId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var bankDetail = await dbContext.BankDetails
                                        .FirstOrDefaultAsync(
                                            b => b.EmployeeId == currentUser.EmployeeId && b.EffectiveTo == null,
                                            ct);

        var isNew = false;
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        if (bankDetail != null)
        {
            dbContext.RequireVersion<BankDetail>(bankDetail, req.IfMatch);

            if (bankDetail.BankName == req.BankName &&
                bankDetail.AccountNumber == req.AccountNumber &&
                bankDetail.BankRoutingCode == req.BankRoutingCode &&
                bankDetail.NationalTaxId == req.NationalTaxId)
            {
                await Send.OkAsync(Map.FromEntity(bankDetail), ct);

                return;
            }

            await using var trx = await dbContext.Database.BeginTransactionAsync(ct);

            // End-date the old record.
            bankDetail.EffectiveTo = today;
            await dbContext.SaveChangesAsync(ct);

            // Insert the new active temporal record
            var newDetail = Map.ToEntity(req, currentUser.OrganizationId.Value, currentUser.EmployeeId.Value, today);
            dbContext.BankDetails.Add(newDetail);
            await dbContext.SaveChangesAsync(ct);

            await trx.CommitAsync(ct);
            bankDetail = newDetail;
        }
        else
        {
            bankDetail = Map.ToEntity(req, currentUser.OrganizationId.Value, currentUser.EmployeeId.Value, today);
            dbContext.BankDetails.Add(bankDetail);
            await dbContext.SaveChangesAsync(ct);
            isNew = true;
        }

        var response = Map.FromEntity(bankDetail);

        if (isNew)
            await Send.CreatedAtAsync<GetMeEndpoint>(null, response, cancellation: ct);
        else
            await Send.OkAsync(response, ct);
    }
}

public sealed class UpdateMeBankDetailMapper : Mapper<UpsertBankDetailRequest, BankDetailDto, BankDetail>
{
    public BankDetail ToEntity(UpsertBankDetailRequest r, Guid organizationId, Guid employeeId, DateOnly today)
        => new()
        {
            OrganizationId = organizationId,
            EmployeeId = employeeId,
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