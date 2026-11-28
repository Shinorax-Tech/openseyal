using System.Text.Json;
using AppAny.Quartz.EntityFrameworkCore.Migrations;
using AppAny.Quartz.EntityFrameworkCore.Migrations.PostgreSQL;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using NetTopologySuite.Geometries;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Agent;
using Seyal.Domain.Entities.Announcements;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Entities.Notifications;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Entities.Statutory;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;
using File = Seyal.Domain.Entities.File;

namespace Seyal.Data;

public sealed class AppDbContext : DbContext
{
    private const string RedactedAuditValue = "[REDACTED]";
    private static readonly EffectiveAssignmentInterceptor _assignmentInterceptor = new();

    private static readonly HashSet<string> _sensitiveAuditProperties =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "AccountNumber",
        "BankRoutingCode",
        "NationalTaxId",
        "PanNumber",
        "TanNumber",
        nameof(Organization.GstNumber),
        nameof(Employee.EmergencyContactName),
        nameof(Employee.EmergencyContactPhone),

        // Contains tax identifiers, medical/disability information, and other
        // supporting information whose schema varies by investment type.
        "Details", "Handoff", "MagicTokenHash", "ProtectedPayload",
        "AdditionalDetails"
    ];

    private readonly ICurrentUserService? _auditIdentity;
    private readonly HashSet<Invitation> _permanentlyDeletedInvitations = [];

    private readonly TimeProvider? _timeProvider;

    public AppDbContext(DbContextOptions<AppDbContext> options,
                        ICurrentUserService? currentUserService = null,
                        TimeProvider? timeProvider = null) : base(options)
    {
        _auditIdentity = currentUserService;
        _timeProvider = timeProvider;

        // Convert soft deletes before EF clears nullable references or cascades to dependents.
        ChangeTracker.CascadeDeleteTiming = CascadeTiming.OnSaveChanges;
    }

    internal TimeProvider Clock => _timeProvider ?? TimeProvider.System;
    internal string? OutboundOperationKey { get; set; }

    internal Dictionary<(Guid OrganizationId, Guid UserId), (long User, long Organization)> AuthorizationSnapshots
    {
        get;
    } =
        new();

    internal HierarchyGraph? EmployeeHierarchy { get; set; }

    internal HierarchyGraph? DesignationHierarchy { get; set; }

    // Actor identity is audit metadata only; permissions never enter persistence.
    internal bool IsUserRequest => _auditIdentity?.IsAuthenticated == true || AuditUserId.HasValue;

    internal Guid? AuditUserId
    {
        get => field ?? _auditIdentity?.UserId;
        set;
    }

    internal Guid? AuditEmployeeId
    {
        get => field ?? _auditIdentity?.EmployeeId;
        set;
    }

    public Guid? CurrentOrganizationId
    {
        get => field ?? _auditIdentity?.OrganizationId;
        set;
    }

    public DbSet<ApprovalConfiguration> ApprovalConfigurations => Set<ApprovalConfiguration>();
    public DbSet<ApprovalRound> ApprovalRounds => Set<ApprovalRound>();
    public DbSet<RequestApprovalStep> RequestApprovalSteps => Set<RequestApprovalStep>();

    public DbSet<BranchDocumentRequirement> BranchDocumentRequirements => Set<BranchDocumentRequirement>();
    public DbSet<OnboardingTemplate> OnboardingTemplates => Set<OnboardingTemplate>();
    public DbSet<CandidateOnboarding> CandidateOnboardings => Set<CandidateOnboarding>();
    public DbSet<CandidateDocument> CandidateDocuments => Set<CandidateDocument>();
    public DbSet<OnboardingDispatch> OnboardingDispatches => Set<OnboardingDispatch>();
    public DbSet<CandidatePortalActivity> CandidatePortalActivities => Set<CandidatePortalActivity>();

    // Core
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<BranchEmployeeCodeSequence> BranchEmployeeCodeSequences => Set<BranchEmployeeCodeSequence>();
    public DbSet<BranchCronExecution> BranchCronExecutions => Set<BranchCronExecution>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<EmployeeSupervisor> EmployeeSupervisors => Set<EmployeeSupervisor>();
    public DbSet<EmployeeAssignment> EmployeeAssignments => Set<EmployeeAssignment>();
    public DbSet<RequestDayAllocation> RequestDayAllocations => Set<RequestDayAllocation>();
    public DbSet<PayslipBranchAllocation> PayslipBranchAllocations => Set<PayslipBranchAllocation>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<Address> Addresses => Set<Address>();
    public DbSet<Designation> Designations => Set<Designation>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<ProfileImage> ProfileImages => Set<ProfileImage>();

    // RBAC & Invitations
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<InvitationRole> InvitationRoles => Set<InvitationRole>();
    public DbSet<InvitationSupervisor> InvitationSupervisors => Set<InvitationSupervisor>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();

    public DbSet<AnnouncementAudienceGroup> AnnouncementAudienceGroups => Set<AnnouncementAudienceGroup>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<AnnouncementBranchTarget> AnnouncementBranchTargets => Set<AnnouncementBranchTarget>();
    public DbSet<AnnouncementDepartmentTarget> AnnouncementDepartmentTargets => Set<AnnouncementDepartmentTarget>();
    public DbSet<AnnouncementDesignationTarget> AnnouncementDesignationTargets => Set<AnnouncementDesignationTarget>();
    public DbSet<AnnouncementReceipt> AnnouncementReceipts => Set<AnnouncementReceipt>();

    // Notifications
    public DbSet<InAppNotification> InAppNotifications => Set<InAppNotification>();
    public DbSet<NotificationTemplate> NotificationTemplates => Set<NotificationTemplate>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();

    // Leave & Reimbursement
    public DbSet<OshLeaveRegisterEntry> OshLeaveRegisterEntries => Set<OshLeaveRegisterEntry>();
    public DbSet<StatutoryLeaveReviewIssue> StatutoryLeaveReviewIssues => Set<StatutoryLeaveReviewIssue>();
    public DbSet<StatutoryLeaveCashout> StatutoryLeaveCashouts => Set<StatutoryLeaveCashout>();

    public DbSet<StatutoryLeaveCashoutAllocation> StatutoryLeaveCashoutAllocations
        => Set<StatutoryLeaveCashoutAllocation>();

    public DbSet<StatutoryLeaveCorrection> StatutoryLeaveCorrections => Set<StatutoryLeaveCorrection>();
    public DbSet<StatutoryLeaveLot> StatutoryLeaveLots => Set<StatutoryLeaveLot>();
    public DbSet<StatutoryLeaveAllocation> StatutoryLeaveAllocations => Set<StatutoryLeaveAllocation>();

    public DbSet<OrganizationLeaveEncashmentSnapshot> OrganizationLeaveEncashmentSnapshots
        => Set<OrganizationLeaveEncashmentSnapshot>();

    public DbSet<EarnedLeaveBenefitCheckpoint> EarnedLeaveBenefitCheckpoints => Set<EarnedLeaveBenefitCheckpoint>();
    public DbSet<EarnedLeaveBenefitSchedule> EarnedLeaveBenefitSchedules => Set<EarnedLeaveBenefitSchedule>();
    public DbSet<EarnedLeaveDayFact> EarnedLeaveDayFacts => Set<EarnedLeaveDayFact>();
    public DbSet<EarnedLeaveCoverage> EarnedLeaveCoverages => Set<EarnedLeaveCoverage>();
    public DbSet<LeavePolicy> LeavePolicies => Set<LeavePolicy>();
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();
    public DbSet<LeaveTransaction> LeaveTransactions => Set<LeaveTransaction>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<File> Files => Set<File>();
    public DbSet<EmployeeSeparation> EmployeeSeparations => Set<EmployeeSeparation>();
    public DbSet<ResignationRequest> ResignationRequests => Set<ResignationRequest>();
    public DbSet<ResignationPolicy> ResignationPolicies => Set<ResignationPolicy>();
    internal bool ResignationWorkflowMutation { get; set; }
    internal bool SettlementPaymentMutation { get; set; }

    // Attendance
    public DbSet<TimeSheet> TimeSheets => Set<TimeSheet>();

    public DbSet<AttendanceRegularizationRequest> AttendanceRegularizationRequests
        => Set<AttendanceRegularizationRequest>();

    public DbSet<AttendanceSession> AttendanceSessions => Set<AttendanceSession>();
    public DbSet<AttendancePolicy> AttendancePolicies => Set<AttendancePolicy>();
    public DbSet<WfhPolicy> WfhPolicies => Set<WfhPolicy>();
    public DbSet<WfhBalance> WfhBalances => Set<WfhBalance>();
    public DbSet<WfhRequest> WfhRequests => Set<WfhRequest>();
    public DbSet<WfhRequestAllocation> WfhRequestAllocations => Set<WfhRequestAllocation>();
    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<WorkWeekProfile> WorkWeekProfiles => Set<WorkWeekProfile>();
    public DbSet<PublicHoliday> PublicHolidays => Set<PublicHoliday>();
    public DbSet<PayDeduction> PayDeductions => Set<PayDeduction>();
    public DbSet<OvertimePolicy> OvertimePolicies => Set<OvertimePolicy>();
    public DbSet<DailyProductivityLog> DailyProductivityLogs => Set<DailyProductivityLog>();

    // Payroll
    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();
    public DbSet<PaySlip> PaySlips => Set<PaySlip>();
    public DbSet<PaySlipLineItem> PaySlipLineItems => Set<PaySlipLineItem>();
    public DbSet<Salary> Salaries => Set<Salary>();
    public DbSet<PayrollAdjustment> PayrollAdjustments => Set<PayrollAdjustment>();
    public DbSet<BankDetail> BankDetails => Set<BankDetail>();
    public DbSet<EarningComponent> EarningComponents => Set<EarningComponent>();
    public DbSet<ReimbursementComponent> ReimbursementComponents => Set<ReimbursementComponent>();
    public DbSet<BenefitComponent> BenefitComponents => Set<BenefitComponent>();
    public DbSet<DeductionComponent> DeductionComponents => Set<DeductionComponent>();

    // Statutory Configurations
    public DbSet<EpfConfiguration> EpfConfigurations => Set<EpfConfiguration>();
    public DbSet<EsiConfiguration> EsiConfigurations => Set<EsiConfiguration>();
    public DbSet<ProfessionalTaxConfiguration> ProfessionalTaxConfigurations => Set<ProfessionalTaxConfiguration>();
    public DbSet<ProfessionalTaxSlab> ProfessionalTaxSlabs => Set<ProfessionalTaxSlab>();

    public DbSet<LabourWelfareFundConfiguration> LabourWelfareFundConfigurations
        => Set<LabourWelfareFundConfiguration>();

    public DbSet<OrganisationTaxDetail> OrganisationTaxDetails => Set<OrganisationTaxDetail>();

    // Payroll Workflows
    public DbSet<PaySchedule> PaySchedules => Set<PaySchedule>();
    public DbSet<SalaryRevision> SalaryRevisions => Set<SalaryRevision>();
    public DbSet<EmployeeFbpDeclaration> EmployeeFbpDeclarations => Set<EmployeeFbpDeclaration>();
    public DbSet<ReimbursementBalance> ReimbursementBalances => Set<ReimbursementBalance>();
    public DbSet<ReimbursementClaim> ReimbursementClaims => Set<ReimbursementClaim>();
    public DbSet<SalaryEarning> SalaryEarnings => Set<SalaryEarning>();
    public DbSet<SalaryDeduction> SalaryDeductions => Set<SalaryDeduction>();

    // Investments & Taxes
    public DbSet<InvestmentDeclaration> InvestmentDeclarations => Set<InvestmentDeclaration>();
    public DbSet<InvestmentDeclarationItem> InvestmentDeclarationItems => Set<InvestmentDeclarationItem>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    // Agent
    public DbSet<AgentSession> AgentSessions => Set<AgentSession>();
    public DbSet<SystemAiConfiguration> SystemAiConfigurations => Set<SystemAiConfiguration>();

    // Explicit invitation removal retains SaveChanges organization, audit and concurrency checks.
    internal void RemoveInvitationPermanently(Invitation invitation)
    {
        Invitations.Remove(invitation);
        _permanentlyDeletedInvitations.Add(invitation);
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.AddInterceptors(_assignmentInterceptor);
        base.OnConfiguring(optionsBuilder);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder.Properties<string>().HaveMaxLength(256);
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // CLR reuse only: each workflow keeps its own table, filters and typed round relationships.
        modelBuilder.Ignore<ApprovalRequestBase>();
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        foreach (var requestType in modelBuilder.Model.GetEntityTypes()
                                                .Where(t => typeof(ApprovalRequestBase).IsAssignableFrom(t.ClrType)))
        {
            modelBuilder.Entity(requestType.ClrType).Property(nameof(ApprovalRequestBase.RejectedReason))
                        .HasMaxLength(2000);
            modelBuilder.Entity(requestType.ClrType).HasOne(typeof(Employee), nameof(ApprovalRequestBase.ApprovedBy))
                        .WithMany(
                            requestType.ClrType == typeof(LeaveRequest)
                                ? nameof(Employee.ApprovedLeaveRequests)
                                : null)
                        .HasForeignKey(nameof(ApprovalRequestBase.ApprovedById)).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity(requestType.ClrType).HasOne(typeof(Employee), nameof(ApprovalRequestBase.RejectedBy))
                        .WithMany().HasForeignKey(nameof(ApprovalRequestBase.RejectedById))
                        .OnDelete(DeleteBehavior.Restrict);
        }
        modelBuilder.Entity<Employee>().Navigation(e => e.Organization).AutoInclude();
        modelBuilder.Entity<Employee>().Navigation(e => e.Supervisors).AutoInclude();
        modelBuilder.Entity<Branch>().Navigation(b => b.WorkWeekProfile).AutoInclude();
        modelBuilder.HasDbFunction(typeof(AssignmentSql).GetMethod(nameof(AssignmentSql.OrganizationDate))!)
                    .HasName("seyal_organization_date");
        modelBuilder.HasDbFunction(typeof(ZonedDateSql).GetMethod(nameof(ZonedDateSql.LocalTime))!)
                    .HasName("timezone").IsBuiltIn().HasStoreType("timestamp without time zone");
        modelBuilder.Entity<File>().HasOne<Branch>().WithMany()
                    .HasForeignKey(f => new { f.BranchId, f.OrganizationId })
                    .HasPrincipalKey(b => new { b.Id, b.OrganizationId })
                    .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Employee>().HasAlternateKey(e => new { e.Id, e.OrganizationId });

        foreach (var entityType in modelBuilder.Model.GetEntityTypes().ToArray())
        {
            if (!typeof(IHistoricalOrgStamped).IsAssignableFrom(entityType.ClrType))
                continue;

            modelBuilder.Entity(entityType.ClrType).HasOne(typeof(Branch)).WithMany()
                        .HasForeignKey("BranchId", "OrganizationId").HasPrincipalKey("Id", "OrganizationId")
                        .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity(entityType.ClrType).HasIndex("OrganizationId", "BranchId");

            if (entityType.FindProperty("DepartmentId") != null)
            {
                modelBuilder.Entity(entityType.ClrType).HasOne(typeof(Department)).WithMany()
                            .HasForeignKey("DepartmentId", "OrganizationId").HasPrincipalKey("Id", "OrganizationId")
                            .OnDelete(DeleteBehavior.Restrict);
                modelBuilder.Entity(entityType.ClrType).HasIndex("OrganizationId", "DepartmentId");
            }
        }

        modelBuilder.AddQuartz(builder => builder.UsePostgreSql("qrtz_", "public"));
        EmployeeHistoryRegistry.ValidateModel(modelBuilder.Model);

        // Soft deletion remains a persistence invariant; organization scoping is not used in this deployment.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(BaseEntity).IsAssignableFrom(entityType.ClrType))
            {
                var method = typeof(AppDbContext)
                             .GetMethod(nameof(ApplyQueryFilters), BindingFlags.NonPublic | BindingFlags.Instance)!
                             .MakeGenericMethod(entityType.ClrType);

                method.Invoke(this, [modelBuilder]);
            }
        }
    }

    private void ApplyQueryFilters<T>(ModelBuilder builder) where T : BaseEntity
    {
        // Apply SoftDelete filter globally to entities implementing ICanSoftDelete
        if (typeof(ICanSoftDelete).IsAssignableFrom(typeof(T)))
            builder.Entity<T>().HasQueryFilter("SoftDelete", e => ((ICanSoftDelete)e).DeletedAt == null);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
        => throw new NotSupportedException("Use SaveChangesAsync so persistence invariants are prepared.");

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        => SaveChangesAsync(true, cancellationToken);

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
                                                     CancellationToken cancellationToken = default)
    {
        await using var saveTransaction = Database.CurrentTransaction == null
                                              ? await Database.BeginTransactionAsync(cancellationToken)
                                              : null;
        ChangeTracker.DetectChanges();

        if (ChangeTracker.Entries<EarnedLeaveCoverage>()
                         .Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Published earned-leave coverage is immutable.");

        if (ChangeTracker.Entries<EarnedLeaveDayFact>()
                         .Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Reviewed earned-leave day facts are immutable.");

        if (ChangeTracker.Entries<EarnedLeaveBenefitSchedule>()
                         .Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Published earned-leave benefit schedules are immutable.");

        if (ChangeTracker.Entries<OrganizationLeaveEncashmentSnapshot>().Any(e => e.State == EntityState.Deleted ||
                (e.State == EntityState.Modified &&
                 e.Properties.Any(p => p.IsModified &&
                                       p.Metadata.Name !=
                                       nameof(OrganizationLeaveEncashmentSnapshot
                                           .State)))))
            throw new InvalidOperationException("Organization leave encashment quotes are immutable.");

        if (ChangeTracker.Entries<StatutoryLeaveCashout>().Any(e => e.State == EntityState.Deleted ||
                                                                    (e.State == EntityState.Modified &&
                                                                     e.Properties.Any(p => p.IsModified &&
                                                                         p.Metadata.Name !=
                                                                         nameof(StatutoryLeaveCashout.State) &&
                                                                         p.Metadata.Name !=
                                                                         nameof(StatutoryLeaveCashout.PaySlipId)))))
            throw new InvalidOperationException("Approved statutory leave quotes are immutable.");

        if (ChangeTracker.Entries<OshLeaveRegisterEntry>()
                         .Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Reviewed Form XX register pages are immutable.");

        if (ChangeTracker.Entries<StatutoryLeaveCorrection>()
                         .Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Statutory leave corrections are immutable.");

        await OrganizationRelationshipIntegrity.ValidateAsync(this, cancellationToken);
        await ShiftScheduleHistory.PrepareAsync(this, cancellationToken);
        await ApprovalLifecyclePreparation.PrepareAsync(this, cancellationToken);
        await ResignationIntegrity.ValidateAsync(this, cancellationToken);
        await BranchOwnershipPreparation.PrepareAsync(this, _timeProvider ?? TimeProvider.System, cancellationToken);
        await AttendanceSessionIntegrity.ValidateAsync(this, cancellationToken);
        var refreshAuthorizationUsers = ChangeTracker.Entries().Any(e =>
            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted &&
            e.Entity is UserRole or RolePermission or Role or Branch or Department);
        var commitHierarchy = await HierarchyIntegrity.PrepareAsync(this, cancellationToken);
        var now = _timeProvider?.GetUtcNow().UtcDateTime ?? DateTime.UtcNow;

        var entries = ChangeTracker.Entries<BaseEntity>();

        foreach (var entry in entries)
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = now;
                    entry.Entity.UpdatedAt = now;

                    break;
                case EntityState.Modified:
                    entry.Entity.UpdatedAt = now;

                    break;
                case EntityState.Deleted:
                    if (entry.Entity is ICanSoftDelete softDeletable &&
                        !(entry.Entity is Invitation invitation && _permanentlyDeletedInvitations.Contains(invitation)))
                    {
                        entry.State = EntityState.Modified;
                        softDeletable.DeletedAt = now;
                    }

                    break;
                case EntityState.Detached:
                case EntityState.Unchanged:
                default:
                    break;
            }
        }

        var auditEntries = GenerateAuditLogs(now);

        // Add the generated audit logs to the context
        if (auditEntries.Count > 0)
            AuditLogs.AddRange(auditEntries);

        var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        _permanentlyDeletedInvitations.Clear();

        if (refreshAuthorizationUsers)
        {
            await Database.ExecuteSqlRawAsync(
                "SET CONSTRAINTS user_grant_revision, role_revision, role_permission_revision, branch_revision, department_revision IMMEDIATE",
                cancellationToken);
            await Database.ExecuteSqlRawAsync(
                "SET CONSTRAINTS user_grant_revision, role_revision, role_permission_revision, branch_revision, department_revision DEFERRED",
                cancellationToken);
            foreach (var entry in ChangeTracker.Entries<User>().Where(e => e.State == EntityState.Unchanged).ToArray())
                await entry.ReloadAsync(cancellationToken);
        }
        AuthorizationSnapshots.Clear();
        commitHierarchy();

        if (saveTransaction != null)
        {
            await saveTransaction.CommitAsync(cancellationToken);
            EmployeeHierarchy = null;
            DesignationHierarchy = null;
        }

        return result;
    }

    private List<AuditLog> GenerateAuditLogs(DateTime now)
    {
        var auditLogs = new List<AuditLog>();

        var auditOrganizationId = CurrentOrganizationId;

        if (auditOrganizationId == null)
            return auditLogs;

        // Find manual logs created by the developer in this transaction
        var manualLogs = ChangeTracker.Entries<AuditLog>()
                                      .Where(e => e.State == EntityState.Added)
                                      .Select(e => e.Entity)
                                      .ToList();

        // Find all added, modified, or deleted entities (excluding AuditLogs themselves)
        var auditableEntries = ChangeTracker.Entries<BaseEntity>()
                                            .Where(e => e.Entity is not (AuditLog or InAppNotification) &&
                                                        e.State is EntityState.Added or
                                                                   EntityState.Modified or
                                                                   EntityState.Deleted)
                                            .ToList();

        foreach (var entry in auditableEntries)
        {
            if (!IsUserRequest && entry.Entity is not IHistoricalOrgStamped)
                continue;

            var entityId = entry.Entity.Id.ToString();
            var entityType = entry.Entity.GetType().Name;

            var changes = new Dictionary<string, object?>();
            var defaultActionType = AuditActionType.Updated;

            switch (entry.State)
            {
                case EntityState.Added:
                    defaultActionType = AuditActionType.Created;
                    foreach (var prop in entry.Properties.Where(p => !p.IsTemporary))
                        changes[prop.Metadata.Name] = ToAuditValue(prop.Metadata.Name, prop.CurrentValue);

                    break;

                case EntityState.Deleted:
                    defaultActionType = AuditActionType.HardDeleted;
                    foreach (var prop in entry.Properties)
                        changes[prop.Metadata.Name] = ToAuditValue(prop.Metadata.Name, prop.OriginalValue);

                    break;

                case EntityState.Modified:
                    // Determine specific delete/restore states vs standard update
                    if (entry.Entity is ICanSoftDelete soft &&
                        entry.Property(nameof(ICanSoftDelete.DeletedAt)).IsModified)
                    {
                        defaultActionType = soft.DeletedAt != null
                                                ? AuditActionType.SoftDeleted
                                                : AuditActionType.Restored;
                    }

                    // Log only the properties that actually changed
                    foreach (var prop in entry.Properties.Where(p => p.IsModified))
                    {
                        // Ignore system tracking columns in the diff
                        if (prop.Metadata.Name is nameof(BaseEntity.UpdatedAt) or "xmin")
                            continue;

                        changes[prop.Metadata.Name] = _sensitiveAuditProperties.Contains(prop.Metadata.Name)
                                                          ? RedactedAuditValue
                                                          : new
                                                          {
                                                              Old = ToAuditValue(
                                                                  prop.Metadata.Name,
                                                                  prop.OriginalValue),
                                                              New = ToAuditValue(prop.Metadata.Name, prop.CurrentValue)
                                                          };
                    }

                    break;
                case EntityState.Detached:
                case EntityState.Unchanged:
                default:
                    break;
            }

            if (changes.Count <= 0)
                continue;

            // Check if a manual log was already added for this exact entity in this exact transaction
            var manualLog = manualLogs.FirstOrDefault(m => m.EntityId == entityId && m.EntityType == entityType);

            if (manualLog != null)
            {
                // Merge automatic diff into the manual log, preventing a duplicate record.
                // We only inject this if the manual log didn't explicitly provide its own JSON payload.
                if (string.IsNullOrEmpty(manualLog.Changes))
                    manualLog.Changes = JsonSerializer.Serialize(changes);
            }
            else
            {
                // No manual log existed, create a fully automatic one
                auditLogs.Add(
                    new()
                    {
                        OrganizationId = auditOrganizationId.Value,
                        CreatedAt = now,
                        UpdatedAt = now,
                        BranchId = entry.Entity is IHistoricalOrgStamped owned
                                       ? owned.BranchId
                                       : entry.Metadata.FindProperty("BranchId") != null
                                           ? (Guid?)entry.Property("BranchId").CurrentValue
                                           : null,
                        UserId = AuditUserId,
                        EmployeeId = AuditEmployeeId,
                        EntityType = entityType,
                        EntityId = entityId,
                        ActionType = defaultActionType,
                        Changes = JsonSerializer.Serialize(changes)
                    });
            }
        }

        return auditLogs;
    }

    private static object? ToAuditValue(string propertyName, object? value)
    {
        if (_sensitiveAuditProperties.Contains(propertyName))
            return RedactedAuditValue;

        return value is Point point
                   ? point.IsEmpty
                         ? null
                         : new { Longitude = point.X, Latitude = point.Y, point.SRID }
                   : value;
    }
}