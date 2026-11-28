using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Employees.Supervisors;

public class BatchUpdateSupervisorsRequest
{
    public List<UpdateSupervisorsRequest?> Items { get; set; } = [];
}

public class BatchUpdateSupervisorsEndpoint(AppDbContext source, ICurrentUserService user)
    : Endpoint<BatchUpdateSupervisorsRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Patch("employees/batch/supervisors");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(BatchUpdateSupervisorsRequest req, CancellationToken ct)
    {
        if (req.Items == null || req.Items.Count is < 1 or > 500)
            throw new ApiException(400, "Batch size must be between 1 and 500.");

        await using var transaction = await source.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var seen = new HashSet<Guid>();

        for (var index = 0; index < req.Items.Count; index++)
        {
            await using var itemSavepoint = await BatchItemSavepoint.BeginAsync(source, response, index, ct);

            try
            {
                var item = req.Items[index];

                if (item == null || item.Id == Guid.Empty || !seen.Add(item.Id))
                    throw new ApiException(400, "Each item must have a unique Id.");

                var employee = await SupervisorReplacement.ReplaceAsync(source, user, item, ct, false);

                if (!await itemSavepoint.SaveAsync(ct))
                {
                    var failure = response.Failed.Single(f => f.Index == index);
                    failure.Errors = new() { ["Item"] = failure.Errors.Values.SelectMany(v => v).ToArray() };

                    continue;
                }
                response.Successful.Add(
                    new()
                    {
                        Index = index, Id = item.Id, Status = 200,
                        ConcurrencyToken = employee.xmin.ToString()
                    });
            }
            catch (ApiException ex) { Fail(index, ex.StatusCode, ex.Message); }
            catch (DbUpdateConcurrencyException) { Fail(index, 412, "Employee changed concurrently."); }
        }
        await transaction.CommitAsync(ct);
        await Send.ResponseAsync(response, 207, ct);

        void Fail(int index, int status, string message)
            => response.Failed.Add(new() { Index = index, Status = status, Errors = new() { ["Item"] = [message] } });
    }
}