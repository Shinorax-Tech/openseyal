using System.Text.Json;
using Seyal.Data;
using Seyal.Domain.Entities.Leave;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

internal static class OshLeaveRegisterReads
{
    public static IQueryable<OshLeaveRegisterEntry> Latest(AppDbContext db, GetOshLeaveRegisterRequest req)
        => db.OshLeaveRegisterEntries.AsNoTracking()
             .Where(r => r.EmployeeId == req.EmployeeId &&
                         r.Year == req.Year &&
                         (req.BranchId == null || r.BranchId == req.BranchId))
             .OrderByDescending(r => r.Revision);

    public static OshLeaveRegisterResponse ReadPage(OshLeaveRegisterEntry row)
        => JsonSerializer.Deserialize<OshLeaveRegisterResponse>(row.RecordJson)! with
        {
            ConcurrencyToken = row.xmin.ToString(),
            BranchId = row.BranchId
        };
}