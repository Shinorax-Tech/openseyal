using Microsoft.EntityFrameworkCore.Migrations;

namespace Seyal.Migrations;

public partial class _20261128141006_InitialCreate
{
    private static readonly string[] OwnedTables =
    [
        "TimeSheets", "AttendanceSessions", "DailyProductivityLogs", "PayDeductions", "Salaries", "PayrollAdjustments",
        "ReimbursementClaims", "PaySlips", "RequestDayAllocations", "PayslipBranchAllocations", "LeaveRequests",
        "WfhRequests", "InvestmentDeclarations", "EmployeeFbpDeclarations", "SalaryRevisions", "EmployeeSeparations",
        "LeaveTransactions", "ApprovalRounds", "RequestApprovalSteps"
    ];

    private static void AddDatabaseGuards(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            CREATE EXTENSION IF NOT EXISTS btree_gist;
            CREATE OR REPLACE FUNCTION seyal_organization_date(organization_id uuid) RETURNS date
            LANGUAGE sql STABLE AS $function$
                SELECT (CURRENT_TIMESTAMP AT TIME ZONE "Timezone")::date FROM "Organizations" WHERE "Id" = organization_id
            $function$;
            ALTER TABLE "EmployeeAssignments" ADD CONSTRAINT "EX_EmployeeAssignments_ActiveDates"
                EXCLUDE USING gist ("OrganizationId" WITH =, "EmployeeId" WITH =,
                    daterange("EffectiveFrom", "EffectiveTo", '[)') WITH &&)
                WHERE ("CancelledAt" IS NULL) DEFERRABLE INITIALLY DEFERRED;

            CREATE FUNCTION seyal_snapshot_immutable() RETURNS trigger LANGUAGE plpgsql AS $function$
            BEGIN
                IF NEW."OrganizationId" IS DISTINCT FROM OLD."OrganizationId" OR NEW."EmployeeId" IS DISTINCT FROM OLD."EmployeeId"
                   OR NEW."BranchId" IS DISTINCT FROM OLD."BranchId" OR NEW."BranchName" IS DISTINCT FROM OLD."BranchName"
                   OR NEW."DepartmentId" IS DISTINCT FROM OLD."DepartmentId" OR NEW."DepartmentName" IS DISTINCT FROM OLD."DepartmentName" THEN
                    RAISE EXCEPTION 'Transaction branch ownership is immutable' USING ERRCODE = '23514';
                END IF;
                IF TG_TABLE_NAME = 'ReimbursementClaims' AND to_jsonb(NEW)->'ClaimDate' IS DISTINCT FROM to_jsonb(OLD)->'ClaimDate'
                   OR TG_TABLE_NAME = 'PayrollAdjustments' AND to_jsonb(NEW)->'AttributionDate' IS DISTINCT FROM to_jsonb(OLD)->'AttributionDate' THEN
                    RAISE EXCEPTION 'Transaction attribution date is immutable' USING ERRCODE = '23514';
                END IF;
                IF TG_TABLE_NAME = 'RequestDayAllocations' AND NEW IS DISTINCT FROM OLD THEN
                    RAISE EXCEPTION 'Request day allocations are immutable' USING ERRCODE = '23514';
                END IF;
                RETURN NEW;
            END $function$;

            CREATE FUNCTION seyal_timezone_immutable() RETURNS trigger LANGUAGE plpgsql AS $function$
            BEGIN
                IF NEW."Timezone" IS DISTINCT FROM OLD."Timezone" AND EXISTS
                    (SELECT 1 FROM "EmployeeAssignments" WHERE "OrganizationId" = OLD."Id") THEN
                    RAISE EXCEPTION 'Organization timezone cannot change after assignment history exists' USING ERRCODE = '23514';
                END IF;
                RETURN NEW;
            END $function$;
            CREATE TRIGGER organization_timezone_immutable BEFORE UPDATE ON "Organizations"
                FOR EACH ROW EXECUTE FUNCTION seyal_timezone_immutable();

            CREATE FUNCTION seyal_leave_attribution_immutable() RETURNS trigger LANGUAGE plpgsql AS $function$
            BEGIN
                IF NEW."AttributionDate" IS DISTINCT FROM OLD."AttributionDate" THEN
                    RAISE EXCEPTION 'Leave ledger attribution date is immutable' USING ERRCODE = '23514';
                END IF;
                RETURN NEW;
            END $function$;
            CREATE TRIGGER leave_attribution_immutable BEFORE UPDATE ON "LeaveTransactions"
                FOR EACH ROW EXECUTE FUNCTION seyal_leave_attribution_immutable();

            CREATE FUNCTION seyal_final_allocation_immutable() RETURNS trigger LANGUAGE plpgsql AS $function$
            DECLARE slip_id uuid; slip_status integer;
            BEGIN
                IF TG_OP = 'DELETE' THEN slip_id := OLD."PaySlipId"; ELSE slip_id := NEW."PaySlipId"; END IF;
                SELECT "Status" INTO slip_status FROM "PaySlips" WHERE "Id" = slip_id FOR SHARE;
                IF slip_status IS NOT NULL AND slip_status <> 0 THEN
                    RAISE EXCEPTION 'Finalized payslip allocations are immutable' USING ERRCODE = '23514';
                END IF;
                IF TG_OP = 'DELETE' THEN RETURN OLD; ELSE RETURN NEW; END IF;
            END $function$;
            CREATE TRIGGER payslip_allocation_immutable BEFORE INSERT OR UPDATE OR DELETE ON "PayslipBranchAllocations"
                FOR EACH ROW EXECUTE FUNCTION seyal_final_allocation_immutable();
            CREATE FUNCTION seyal_final_slip_delete_guard() RETURNS trigger LANGUAGE plpgsql AS $function$
            BEGIN
                IF OLD."Status" <> 0 THEN RAISE EXCEPTION 'Finalized payslips cannot be deleted' USING ERRCODE = '23514'; END IF;
                RETURN OLD;
            END $function$;
            CREATE TRIGGER final_slip_delete_guard BEFORE DELETE ON "PaySlips"
                FOR EACH ROW EXECUTE FUNCTION seyal_final_slip_delete_guard();

            CREATE FUNCTION seyal_bump_user_revisions(user_ids uuid[]) RETURNS void LANGUAGE plpgsql AS $function$
            BEGIN
                PERFORM "Id" FROM "Users" WHERE "Id" = ANY(user_ids) ORDER BY "Id" FOR UPDATE;
                UPDATE "Users" SET "AuthorizationRevision" = "AuthorizationRevision" + 1 WHERE "Id" = ANY(user_ids);
            END $function$;

            CREATE FUNCTION seyal_grant_revision() RETURNS trigger LANGUAGE plpgsql AS $function$
            BEGIN
                IF TG_OP = 'INSERT' THEN PERFORM seyal_bump_user_revisions(ARRAY[NEW."UserId"]);
                ELSIF TG_OP = 'DELETE' THEN PERFORM seyal_bump_user_revisions(ARRAY[OLD."UserId"]);
                ELSE PERFORM seyal_bump_user_revisions(ARRAY[OLD."UserId", NEW."UserId"]); END IF;
                RETURN NULL;
            END $function$;
            CREATE CONSTRAINT TRIGGER user_grant_revision AFTER INSERT OR UPDATE OR DELETE ON "UserRoles"
                DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION seyal_grant_revision();

            CREATE FUNCTION seyal_role_revision() RETURNS trigger LANGUAGE plpgsql AS $function$
            DECLARE role_ids uuid[]; user_ids uuid[];
            BEGIN
                IF TG_TABLE_NAME = 'Roles' THEN
                    IF TG_OP = 'INSERT' THEN role_ids := ARRAY[NEW."Id"];
                    ELSIF TG_OP = 'DELETE' THEN role_ids := ARRAY[OLD."Id"];
                    ELSE role_ids := ARRAY[OLD."Id", NEW."Id"]; END IF;
                ELSE
                    IF TG_OP = 'INSERT' THEN role_ids := ARRAY[NEW."RoleId"];
                    ELSIF TG_OP = 'DELETE' THEN role_ids := ARRAY[OLD."RoleId"];
                    ELSE role_ids := ARRAY[OLD."RoleId", NEW."RoleId"]; END IF;
                END IF;
                SELECT array_agg(DISTINCT "UserId") INTO user_ids FROM "UserRoles"
                    WHERE "RoleId" = ANY(role_ids) AND "DeletedAt" IS NULL;
                PERFORM seyal_bump_user_revisions(user_ids);
                RETURN NULL;
            END $function$;
            CREATE CONSTRAINT TRIGGER role_revision AFTER INSERT OR UPDATE OR DELETE ON "Roles"
                DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION seyal_role_revision();
            CREATE CONSTRAINT TRIGGER role_permission_revision AFTER INSERT OR UPDATE OR DELETE ON "RolePermissions"
                DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION seyal_role_revision();

            CREATE FUNCTION seyal_branch_revision() RETURNS trigger LANGUAGE plpgsql AS $function$
            DECLARE user_ids uuid[];
            BEGIN
                IF TG_OP = 'DELETE' OR NEW."DeletedAt" IS DISTINCT FROM OLD."DeletedAt" THEN
                    SELECT array_agg(DISTINCT "UserId") INTO user_ids FROM "UserRoles" WHERE "BranchId" = OLD."Id" AND "DeletedAt" IS NULL;
                    PERFORM seyal_bump_user_revisions(user_ids);
                END IF;
                RETURN NULL;
            END $function$;
            CREATE CONSTRAINT TRIGGER branch_revision AFTER UPDATE OR DELETE ON "Branches"
                DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION seyal_branch_revision();

            CREATE FUNCTION seyal_department_revision() RETURNS trigger LANGUAGE plpgsql AS $function$
            BEGIN
                UPDATE "Organizations" SET "AuthorizationRevision" = "AuthorizationRevision" + 1
                    WHERE "Id" = COALESCE(NEW."OrganizationId", OLD."OrganizationId");
                RETURN NULL;
            END $function$;
            CREATE CONSTRAINT TRIGGER department_revision AFTER UPDATE OR DELETE ON "Departments"
                DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION seyal_department_revision();

            CREATE FUNCTION seyal_identity_revision() RETURNS trigger LANGUAGE plpgsql AS $function$
            BEGIN
                IF NEW."OrganizationId" IS DISTINCT FROM OLD."OrganizationId" OR NEW."DeletedAt" IS DISTINCT FROM OLD."DeletedAt" THEN
                    NEW."AuthorizationRevision" := OLD."AuthorizationRevision" + 1;
                END IF;
                RETURN NEW;
            END $function$;
            CREATE TRIGGER identity_revision BEFORE UPDATE ON "Users" FOR EACH ROW EXECUTE FUNCTION seyal_identity_revision();
            """);

        foreach (var table in OwnedTables)
        {
            migrationBuilder.Sql(
                $"CREATE TRIGGER snapshot_immutable BEFORE UPDATE ON \"{table}\" FOR EACH ROW EXECUTE FUNCTION seyal_snapshot_immutable();");
        }
    }

    private static void RemoveDatabaseGuards(MigrationBuilder migrationBuilder)
    {
        foreach (var table in OwnedTables)
            migrationBuilder.Sql($"DROP TRIGGER IF EXISTS snapshot_immutable ON \"{table}\";");
        migrationBuilder.Sql(
            """
            DROP TRIGGER IF EXISTS organization_timezone_immutable ON "Organizations";
            DROP TRIGGER IF EXISTS leave_attribution_immutable ON "LeaveTransactions";
            DROP TRIGGER IF EXISTS payslip_allocation_immutable ON "PayslipBranchAllocations";
            DROP TRIGGER IF EXISTS final_slip_delete_guard ON "PaySlips";
            DROP TRIGGER IF EXISTS user_grant_revision ON "UserRoles";
            DROP TRIGGER IF EXISTS role_revision ON "Roles";
            DROP TRIGGER IF EXISTS role_permission_revision ON "RolePermissions";
            DROP TRIGGER IF EXISTS branch_revision ON "Branches";
            DROP TRIGGER IF EXISTS department_revision ON "Departments";
            DROP FUNCTION IF EXISTS seyal_department_revision();
            DROP TRIGGER IF EXISTS identity_revision ON "Users";
            DROP FUNCTION IF EXISTS seyal_snapshot_immutable(), seyal_timezone_immutable(), seyal_final_allocation_immutable(),
                seyal_final_slip_delete_guard(), seyal_grant_revision(), seyal_role_revision(), seyal_branch_revision(), seyal_identity_revision();
            DROP FUNCTION IF EXISTS seyal_bump_user_revisions(uuid[]), seyal_organization_date(uuid), seyal_leave_attribution_immutable();
            ALTER TABLE "EmployeeAssignments" DROP CONSTRAINT IF EXISTS "EX_EmployeeAssignments_ActiveDates";
            """);
    }

    private static void AddWorkflowGuards(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            CREATE TRIGGER snapshot_immutable BEFORE UPDATE ON "ResignationRequests"
                FOR EACH ROW EXECUTE FUNCTION seyal_snapshot_immutable();
            CREATE FUNCTION seyal_resignation_notice_immutable() RETURNS trigger LANGUAGE plpgsql AS $function$
            BEGIN
                IF NEW."NoticeDate" IS DISTINCT FROM OLD."NoticeDate" THEN
                    RAISE EXCEPTION 'Resignation attribution date is immutable' USING ERRCODE = '23514';
                END IF;
                RETURN NEW;
            END $function$;
            CREATE TRIGGER resignation_notice_immutable BEFORE UPDATE ON "ResignationRequests"
                FOR EACH ROW EXECUTE FUNCTION seyal_resignation_notice_immutable();
            """);
    }

    private static void RemoveWorkflowGuards(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DROP TRIGGER resignation_notice_immutable ON "ResignationRequests";
            DROP TRIGGER snapshot_immutable ON "ResignationRequests";
            DROP FUNCTION seyal_resignation_notice_immutable();
            """);
    }

    private static void AddRegularizationGuards(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            CREATE TRIGGER snapshot_immutable BEFORE UPDATE ON "AttendanceRegularizationRequests"
                FOR EACH ROW EXECUTE FUNCTION seyal_snapshot_immutable();
            CREATE FUNCTION seyal_regularization_date_immutable() RETURNS trigger LANGUAGE plpgsql AS $function$
            BEGIN
                IF NEW."Date" IS DISTINCT FROM OLD."Date" THEN
                    RAISE EXCEPTION 'Regularization attribution date is immutable' USING ERRCODE = '23514';
                END IF;
                RETURN NEW;
            END $function$;
            CREATE TRIGGER regularization_date_immutable BEFORE UPDATE ON "AttendanceRegularizationRequests"
                FOR EACH ROW EXECUTE FUNCTION seyal_regularization_date_immutable();
            """);
    }

    private static void RemoveRegularizationGuards(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DROP TRIGGER regularization_date_immutable ON "AttendanceRegularizationRequests";
            DROP TRIGGER snapshot_immutable ON "AttendanceRegularizationRequests";
            DROP FUNCTION seyal_regularization_date_immutable();
            """);
    }

}
