using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using EF = Microsoft.EntityFrameworkCore.EF;
using EntityState = Microsoft.EntityFrameworkCore.EntityState;

namespace Seyal.Domain.Services;

public interface IEmployeeCodeGeneratorService
{
    /// <summary>
    /// Generates the next unique EmployeeCode for an employee joining a given branch.
    /// Safely locks the branch sequence counter to prevent race conditions.
    /// </summary>
    Task<string> GenerateNextCodeAsync(Guid organizationId,
                                       Guid branchId,
                                       DateOnly joinedAt,
                                       CancellationToken ct = default);

    /// <summary>
    /// Validates whether a custom pattern string contains valid tokens and at least one sequence token.
    /// </summary>
    bool ValidatePattern(string pattern, out string? errorMessage);
}

public partial class EmployeeCodeGeneratorService(AppDbContext dbContext, TimeProvider clock)
    : IEmployeeCodeGeneratorService
{
    private static readonly HashSet<string> _allowedSimpleTokens =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "{BRANCH_CODE}",
        "{YYYY}",
        "{YY}",
        "{MM}"
    ];

    public async Task<string> GenerateNextCodeAsync(Guid organizationId,
                                                    Guid branchId,
                                                    DateOnly joinedAt,
                                                    CancellationToken ct = default)
    {
        var branch = await dbContext.Branches
                                    .IgnoreQueryFilters().AsNoTracking().Include(b => b.Organization)
                                    .FirstOrDefaultAsync(
                                        b => b.Id == branchId && b.OrganizationId == organizationId,
                                        ct);

        if (branch == null)
            throw new InvalidOperationException($"Branch {branchId} not found in organization {organizationId}.");

        var pattern = string.IsNullOrWhiteSpace(branch.EmployeeCodePattern)
                          ? "{BRANCH_CODE}-{SEQ:4}"
                          : branch.EmployeeCodePattern;

        var hasExistingTransaction = dbContext.Database.CurrentTransaction != null;
        await using var internalTx = hasExistingTransaction
                                         ? null
                                         : await dbContext.Database.BeginTransactionAsync(
                                               IsolationLevel.ReadCommitted,
                                               ct);

        try
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var newSequenceId = Guid.CreateVersion7();

            await dbContext.Database.ExecuteSqlAsync(
                $"""
                 INSERT INTO "BranchEmployeeCodeSequences" ("Id", "OrganizationId", "BranchId", "LastSequenceNumber", "CreatedAt", "UpdatedAt")
                 VALUES ({newSequenceId}, {organizationId}, {branchId}, 0, {now}, {now})
                 ON CONFLICT ("BranchId") DO NOTHING;
                 """,
                ct);

            var lockedSeq = await dbContext.BranchEmployeeCodeSequences.FromSql(
                                               $"""
                                                SELECT *, xmin FROM "BranchEmployeeCodeSequences"
                                                WHERE "OrganizationId" = {organizationId} AND "BranchId" = {branchId}
                                                FOR UPDATE
                                                """).IgnoreQueryFilters()
                                           .FirstOrDefaultAsync(ct);

            if (lockedSeq == null)
            {
                throw new InvalidOperationException(
                    $"Failed to acquire lock for branch sequence: Branch {branchId}, Organization {organizationId}.");
            }

            var sequenceNum = lockedSeq.LastSequenceNumber;
            string candidateCode;

            while (true)
            {
                sequenceNum++;
                candidateCode = RenderPattern(pattern, branch, joinedAt, sequenceNum);

                var collision = await dbContext.Employees.IgnoreQueryFilters()
                                               .AnyAsync(
                                                   e => e.OrganizationId == organizationId &&
                                                        e.EmployeeCode != null &&
                                                        EF.Functions.ILike(
                                                            e.EmployeeCode,
                                                            candidateCode) &&
                                                        e.DeletedAt == null,
                                                   ct);

                collision = collision ||
                            await dbContext.Invitations.AnyAsync(
                                i =>
                                    i.Status == InvitationStatus.Pending &&
                                    i.CustomEmployeeCode != null &&
                                    i.CustomEmployeeCode.ToUpper() == candidateCode.ToUpper(),
                                ct);

                if (!collision)
                    break;
            }

            lockedSeq.LastSequenceNumber = sequenceNum;
            await dbContext.Database.ExecuteSqlAsync(
                $"UPDATE \"BranchEmployeeCodeSequences\" SET \"LastSequenceNumber\" = {sequenceNum}, \"UpdatedAt\" = {now} WHERE \"Id\" = {lockedSeq.Id}",
                ct);
            dbContext.Entry(lockedSeq).State = EntityState.Detached;

            if (internalTx != null)
                await internalTx.CommitAsync(ct);

            return candidateCode;
        }
        catch
        {
            if (internalTx != null)
                await internalTx.RollbackAsync(ct);

            throw;
        }
    }

    public bool ValidatePattern(string pattern, out string? errorMessage)
    {
        errorMessage = null;

        if (string.IsNullOrWhiteSpace(pattern))
        {
            errorMessage = "Pattern cannot be empty.";

            return false;
        }

        if (pattern.Length > 128)
        {
            errorMessage = "Pattern cannot exceed 128 characters.";

            return false;
        }

        var matches = TokenRegex().Matches(pattern);
        var hasSeq = false;

        foreach (Match match in matches)
        {
            var token = match.Value;

            if (SeqTokenRegex().IsMatch(token))
            {
                hasSeq = true;

                continue;
            }

            if (OrganizationTokenRegex().IsMatch(token))
                continue;

            if (_allowedSimpleTokens.Contains(token))
                continue;

            errorMessage = $"Invalid token '{token}' in pattern.";

            return false;
        }

        if (!hasSeq)
        {
            errorMessage = "Pattern must include a sequence token like {SEQ} or {SEQ:4}.";

            return false;
        }

        return true;
    }

    public static string RenderPattern(string pattern, Branch branch, DateOnly joinedAt, int sequenceNumber)
    {
        var result = pattern;

        // {BRANCH_CODE}
        result = result.Replace("{BRANCH_CODE}", branch.Code.ToUpperInvariant(), StringComparison.OrdinalIgnoreCase);

        // {YYYY}, {YY}, {MM}
        result = result.Replace(
            "{YYYY}",
            joinedAt.ToString("yyyy", CultureInfo.InvariantCulture),
            StringComparison.OrdinalIgnoreCase);
        result = result.Replace(
            "{YY}",
            joinedAt.ToString("yy", CultureInfo.InvariantCulture),
            StringComparison.OrdinalIgnoreCase);
        result = result.Replace(
            "{MM}",
            joinedAt.ToString("MM", CultureInfo.InvariantCulture),
            StringComparison.OrdinalIgnoreCase);

        // {ORGANIZATION_CODE} / {ORGANIZATION_NAME} with optional length
        result = OrganizationTokenRegex().Replace(
            result,
            m =>
            {
                var organizationName = branch.Organization.Name;
                var clean = CleanAlphaNumericRegex().Replace(organizationName, "").ToUpperInvariant();

                if (m.Groups[1].Success && int.TryParse(m.Groups[1].Value, out var len) && len > 0)
                    return clean.Length > len ? clean[..len] : clean;

                return clean.Length > 4 ? clean[..4] : clean;
            });

        // {SEQ} / {SEQ:N}
        result = SeqTokenRegex().Replace(
            result,
            m =>
            {
                var padLength = 4;
                if (m.Groups[1].Success && int.TryParse(m.Groups[1].Value, out var parsedLen) && parsedLen > 0)
                    padLength = Math.Min(parsedLen, 12);

                return sequenceNumber.ToString().PadLeft(padLength, '0');
            });

        return result;
    }

    [GeneratedRegex(@"\{[A-Za-z0-9_:]+\}")]
    private static partial Regex TokenRegex();

    [GeneratedRegex(@"\{SEQ(?::(\d+))?\}", RegexOptions.IgnoreCase)]
    private static partial Regex SeqTokenRegex();

    [GeneratedRegex(@"\{(?:ORGANIZATION_CODE|ORGANIZATION_NAME)(?::(\d+))?\}", RegexOptions.IgnoreCase)]
    private static partial Regex OrganizationTokenRegex();

    [GeneratedRegex(@"[^a-zA-Z0-9]")]
    private static partial Regex CleanAlphaNumericRegex();
}