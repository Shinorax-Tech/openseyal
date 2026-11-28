using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services;

public class EmployeeCodeGeneratorServiceTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private readonly EmployeeCodeGeneratorService _validatorSut = new(null!, TimeProvider.System);

#region Pattern Validation Tests

    [Theory, InlineData("{BRANCH_CODE}-{SEQ:4}"), InlineData("EMP-{YYYY}-{MM}-{SEQ:6}"),
     InlineData("{BRANCH_CODE}-{YY}-{SEQ}"), InlineData("STAFF-{BRANCH_CODE}-{SEQ:1}")]
    public void ValidatePattern_ValidPatterns_ReturnsTrue(string pattern)
    {
        var isValid = _validatorSut.ValidatePattern(pattern, out var errorMessage);

        isValid.ShouldBeTrue();
        errorMessage.ShouldBeNull();
    }

    [Theory, InlineData(null), InlineData(""), InlineData("   ")]
    public void ValidatePattern_EmptyOrWhitespace_ReturnsFalse(string? pattern)
    {
        var isValid = _validatorSut.ValidatePattern(pattern!, out var errorMessage);

        isValid.ShouldBeFalse();
        errorMessage.ShouldBe("Pattern cannot be empty.");
    }

    [Fact]
    public void ValidatePattern_Exceeds128Characters_ReturnsFalse()
    {
        var longPattern = "{BRANCH_CODE}-" + new string('A', 115) + "-{SEQ:4}";
        longPattern.Length.ShouldBeGreaterThan(128);

        var isValid = _validatorSut.ValidatePattern(longPattern, out var errorMessage);

        isValid.ShouldBeFalse();
        errorMessage.ShouldBe("Pattern cannot exceed 128 characters.");
    }

    [Theory, InlineData("{BRANCH_CODE}-{YYYY}"), InlineData("EMP-{YYYY}-{MM}"),
     InlineData("{YY}-{BRANCH_CODE}")]
    public void ValidatePattern_MissingSequenceToken_ReturnsFalse(string pattern)
    {
        var isValid = _validatorSut.ValidatePattern(pattern, out var errorMessage);

        isValid.ShouldBeFalse();
        errorMessage.ShouldBe("Pattern must include a sequence token like {SEQ} or {SEQ:4}.");
    }

    [Theory, InlineData("{DEPT_CODE}-{SEQ:4}", "{DEPT_CODE}"), InlineData("{FOOBAR}-{SEQ}", "{FOOBAR}"),
     InlineData("EMP-{INVALID_TOKEN}-{SEQ:3}", "{INVALID_TOKEN}"),
     InlineData("{COMPANY_CODE:3}-{SEQ}", "{COMPANY_CODE:3}"), InlineData("{COMPANY_NAME}-{SEQ}", "{COMPANY_NAME}")]
    public void ValidatePattern_InvalidTokens_ReturnsFalse(string pattern, string expectedBadToken)
    {
        var isValid = _validatorSut.ValidatePattern(pattern, out var errorMessage);

        isValid.ShouldBeFalse();
        errorMessage.ShouldBe($"Invalid token '{expectedBadToken}' in pattern.");
    }

#endregion

#region Code Generation Tests

    [Fact]
    public async Task GenerateNextCodeAsync_BranchDateTokens_RendersCorrectly()
    {
        var now = new DateTimeOffset(2040, 2, 3, 4, 5, 6, TimeSpan.Zero);
        var clock = new Mock<TimeProvider>();
        clock.Setup(c => c.GetUtcNow()).Returns(now);
        SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = clock.Object;
        var branchId = Guid.Empty;
        var joinedDate = new DateOnly(2026, 9, 17);

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId,
                Name = "Headquarters",
                Code = "hq",
                EmployeeCodePattern = "{BRANCH_CODE}-{YYYY}-{YY}-{MM}-{SEQ:4}"
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
            branchId = branch.Id;
        });

        var code = await ExecuteDbContextAsync(async db =>
        {
            var sut = new EmployeeCodeGeneratorService(db, App.Services.GetRequiredService<TimeProvider>());

            return await sut.GenerateNextCodeAsync(DefaultOrganizationId, branchId, joinedDate);
        });

        code.ShouldBe("HQ-2026-26-09-0001");
        await ExecuteDbContextAsync(async db =>
        {
            var sequence = await db.BranchEmployeeCodeSequences.AsNoTracking()
                                   .SingleAsync(s => s.BranchId == branchId);
            sequence.CreatedAt.ShouldBe(now.UtcDateTime);
            sequence.UpdatedAt.ShouldBe(now.UtcDateTime);
        });
    }

    [Fact]
    public async Task GenerateNextCodeAsync_SequenceWidth_RendersCorrectly()
    {
        var branchId = Guid.Empty;
        var joinedDate = new DateOnly(2026, 1, 15);

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId,
                Name = "London",
                Code = "LON",
                EmployeeCodePattern = "{BRANCH_CODE}-{SEQ:6}"
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
            branchId = branch.Id;
        });

        var code = await ExecuteDbContextAsync(async db =>
        {
            var sut = new EmployeeCodeGeneratorService(db, App.Services.GetRequiredService<TimeProvider>());

            return await sut.GenerateNextCodeAsync(DefaultOrganizationId, branchId, joinedDate);
        });

        // "Acme Global Corp & Co." stripped of non-alphanumeric is "ACMEGLOBALCORPCO", truncated to 3 is "ACM"
        code.ShouldBe("LON-000001");
    }

    [Fact]
    public async Task GenerateNextCodeAsync_SequencePadding_RespectsLengthAndClamping()
    {
        var branchId = Guid.Empty;
        var joinedDate = new DateOnly(2026, 5, 20);

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId,
                Name = "Tokyo",
                Code = "TYO",
                EmployeeCodePattern = "{BRANCH_CODE}-{SEQ:6}-{SEQ:20}" // SEQ:20 should clamp to 12
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
            branchId = branch.Id;
        });

        var code = await ExecuteDbContextAsync(async db =>
        {
            var sut = new EmployeeCodeGeneratorService(db, App.Services.GetRequiredService<TimeProvider>());

            return await sut.GenerateNextCodeAsync(DefaultOrganizationId, branchId, joinedDate);
        });

        code.ShouldBe("TYO-000001-000000000001");
    }

    [Fact]
    public async Task GenerateNextCodeAsync_MultipleCalls_IncrementsSequenceNumber()
    {
        var branchId = Guid.Empty;
        var joinedDate = new DateOnly(2026, 3, 10);

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId,
                Name = "Berlin",
                Code = "BER",
                EmployeeCodePattern = "{BRANCH_CODE}-{SEQ:4}"
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
            branchId = branch.Id;
        });

        var code1 = await ExecuteDbContextAsync(async db =>
        {
            var sut = new EmployeeCodeGeneratorService(db, App.Services.GetRequiredService<TimeProvider>());

            return await sut.GenerateNextCodeAsync(DefaultOrganizationId, branchId, joinedDate);
        });

        var code2 = await ExecuteDbContextAsync(async db =>
        {
            var sut = new EmployeeCodeGeneratorService(db, App.Services.GetRequiredService<TimeProvider>());

            return await sut.GenerateNextCodeAsync(DefaultOrganizationId, branchId, joinedDate);
        });

        var code3 = await ExecuteDbContextAsync(async db =>
        {
            var sut = new EmployeeCodeGeneratorService(db, App.Services.GetRequiredService<TimeProvider>());

            return await sut.GenerateNextCodeAsync(DefaultOrganizationId, branchId, joinedDate);
        });

        code1.ShouldBe("BER-0001");
        code2.ShouldBe("BER-0002");
        code3.ShouldBe("BER-0003");
    }

    [Fact]
    public async Task GenerateNextCodeAsync_BranchIsolation_DifferentBranchesHaveSeparateSequences()
    {
        var branch1Id = Guid.Empty;
        var branch2Id = Guid.Empty;
        var joinedDate = new DateOnly(2026, 4, 1);

        await ExecuteDbContextAsync(async db =>
        {
            var b1 = new Branch
            {
                OrganizationId = DefaultOrganizationId,
                Name = "Branch Alpha",
                Code = "ALP",
                EmployeeCodePattern = "{BRANCH_CODE}-{SEQ:4}"
            };
            var b2 = new Branch
            {
                OrganizationId = DefaultOrganizationId,
                Name = "Branch Beta",
                Code = "BET",
                EmployeeCodePattern = "{BRANCH_CODE}-{SEQ:4}"
            };
            db.Branches.AddRange(b1, b2);
            await db.SaveChangesAsync();
            branch1Id = b1.Id;
            branch2Id = b2.Id;
        });

        var alp1 = await ExecuteDbContextAsync(async db =>
        {
            var sut = new EmployeeCodeGeneratorService(db, App.Services.GetRequiredService<TimeProvider>());

            return await sut.GenerateNextCodeAsync(DefaultOrganizationId, branch1Id, joinedDate);
        });

        var bet1 = await ExecuteDbContextAsync(async db =>
        {
            var sut = new EmployeeCodeGeneratorService(db, App.Services.GetRequiredService<TimeProvider>());

            return await sut.GenerateNextCodeAsync(DefaultOrganizationId, branch2Id, joinedDate);
        });

        var alp2 = await ExecuteDbContextAsync(async db =>
        {
            var sut = new EmployeeCodeGeneratorService(db, App.Services.GetRequiredService<TimeProvider>());

            return await sut.GenerateNextCodeAsync(DefaultOrganizationId, branch1Id, joinedDate);
        });

        alp1.ShouldBe("ALP-0001");
        bet1.ShouldBe("BET-0001");
        alp2.ShouldBe("ALP-0002");
    }

    [Fact]
    public async Task GenerateNextCodeAsync_CollisionAvoidance_SkipsTakenCodes()
    {
        var branchId = Guid.Empty;
        var joinedDate = new DateOnly(2026, 6, 1);

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId,
                Name = "Sydney",
                Code = "SYD",
                EmployeeCodePattern = "{BRANCH_CODE}-{SEQ:4}"
            };
            db.Branches.Add(branch);

            // Pre-seed an employee that already manually claimed "SYD-0001"
            var user = new User
            {
                Id = Guid.NewGuid(),
                ClerkId = $"clerk_{Guid.NewGuid():N}",
                Email = $"syd_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var emp = new Employee
            {
                UserId = user.Id,
                OrganizationId = DefaultOrganizationId,
                EmployeeCode = "SYD-0001",
                Status = EmployeeStatus.Active,
                JoinedAt = joinedDate,
                DateOfBirth = joinedDate.AddYears(-25),
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = joinedDate, BranchId = branch.Id
                    }
                ]
            };
            db.Employees.Add(emp);

            await db.SaveChangesAsync();
            branchId = branch.Id;
        });

        var code = await ExecuteDbContextAsync(async db =>
        {
            var sut = new EmployeeCodeGeneratorService(db, App.Services.GetRequiredService<TimeProvider>());

            return await sut.GenerateNextCodeAsync(DefaultOrganizationId, branchId, joinedDate);
        });

        // SYD-0001 was taken, so it should skip to SYD-0002
        code.ShouldBe("SYD-0002");
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task GenerateNextCodeAsync_RejectsUnknownBranchOrOrganization(bool useUnknownOrganization)
    {
        var branchId = useUnknownOrganization ? DefaultBranchId : Guid.NewGuid();
        var organizationId = useUnknownOrganization ? Guid.NewGuid() : DefaultOrganizationId;
        var joinedDate = new DateOnly(2026, 1, 1);

        await ExecuteDbContextAsync(async db =>
        {
            var sut = new EmployeeCodeGeneratorService(db, App.Services.GetRequiredService<TimeProvider>());
            var error = await Should.ThrowAsync<InvalidOperationException>(() =>
                            sut.GenerateNextCodeAsync(
                                organizationId,
                                branchId,
                                joinedDate,
                                TestContext.Current.CancellationToken));
            error.Message.ShouldBe($"Branch {branchId} not found in organization {organizationId}.");
        });
    }

#endregion
}