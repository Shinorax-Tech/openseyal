using Seyal.Data;

namespace Seyal.Features.Announcements;

public sealed class AnnouncementRecipientQueries(AppDbContext db, AnnouncementAudienceService audience)
{
    public async Task<IQueryable<AnnouncementRecipientResponse>> QueryAsync(AnnouncementAudienceInput input,
                                                                            Guid authorId,
                                                                            Guid announcementId,
                                                                            CancellationToken ct)
    {
        var employees = await audience.RecipientsAsync(input, authorId, ct);

        return employees.Select(e => new AnnouncementRecipientResponse
        {
            EmployeeId = e.Id, Name = e.User.FirstName + " " + e.User.LastName, EmployeeCode = e.EmployeeCode,
            BranchId = e.BranchId, DepartmentId = e.DepartmentId,
            ReadAt = db.AnnouncementReceipts.Where(r => r.AnnouncementId == announcementId && r.EmployeeId == e.Id)
                       .Select(r => r.ReadAt).FirstOrDefault(),
            AcknowledgedAt = db.AnnouncementReceipts
                               .Where(r => r.AnnouncementId == announcementId && r.EmployeeId == e.Id)
                               .Select(r => r.AcknowledgedAt).FirstOrDefault(),
            IsRead = db.AnnouncementReceipts.Any(r
                => r.AnnouncementId == announcementId && r.EmployeeId == e.Id && r.ReadAt != null),
            IsAcknowledged = db.AnnouncementReceipts.Any(r
                => r.AnnouncementId == announcementId && r.EmployeeId == e.Id && r.AcknowledgedAt != null)
        });
    }
}