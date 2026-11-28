using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace Seyal.Migrations;

/// <inheritdoc />
public partial class _20261128141006_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "public");

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:PostgresExtension:postgis", ",,");

        migrationBuilder.CreateTable(
            name: "qrtz_calendars",
            schema: "public",
            columns: table => new
            {
                sched_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                calendar_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                calendar = table.Column<byte[]>(type: "bytea", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_qrtz_calendars", x => new { x.sched_name, x.calendar_name });
            });

        migrationBuilder.CreateTable(
            name: "qrtz_execution_history",
            schema: "public",
            columns: table => new
            {
                sched_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                entry_id = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                instance_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                job_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                job_group = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_group = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                fired_time = table.Column<long>(type: "bigint", nullable: false),
                run_time = table.Column<long>(type: "bigint", nullable: false),
                succeeded = table.Column<bool>(type: "bool", nullable: false),
                error_message = table.Column<string>(type: "text", maxLength: 256, nullable: true),
                retry_attempt = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                retry_scheduled = table.Column<bool>(type: "bool", nullable: false, defaultValue: false),
                execution_log = table.Column<string>(type: "text", maxLength: 256, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_qrtz_execution_history", x => new { x.sched_name, x.entry_id });
            });

        migrationBuilder.CreateTable(
            name: "qrtz_fired_triggers",
            schema: "public",
            columns: table => new
            {
                sched_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                entry_id = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_group = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                instance_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                fired_time = table.Column<long>(type: "bigint", nullable: false),
                sched_time = table.Column<long>(type: "bigint", nullable: false),
                priority = table.Column<int>(type: "integer", nullable: false),
                state = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                job_name = table.Column<string>(type: "text", maxLength: 256, nullable: true),
                job_group = table.Column<string>(type: "text", maxLength: 256, nullable: true),
                is_nonconcurrent = table.Column<bool>(type: "bool", nullable: false),
                requests_recovery = table.Column<bool>(type: "bool", nullable: true),
                execution_group = table.Column<string>(type: "varchar(200)", maxLength: 256, nullable: true),
                progress = table.Column<int>(type: "integer", nullable: true),
                progress_message = table.Column<string>(type: "varchar(250)", maxLength: 256, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_qrtz_fired_triggers", x => new { x.sched_name, x.entry_id });
            });

        migrationBuilder.CreateTable(
            name: "qrtz_job_details",
            schema: "public",
            columns: table => new
            {
                sched_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                job_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                job_group = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                description = table.Column<string>(type: "text", maxLength: 256, nullable: true),
                job_class_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                is_durable = table.Column<bool>(type: "bool", nullable: false),
                is_nonconcurrent = table.Column<bool>(type: "bool", nullable: false),
                is_update_data = table.Column<bool>(type: "bool", nullable: false),
                requests_recovery = table.Column<bool>(type: "bool", nullable: false),
                job_data = table.Column<byte[]>(type: "bytea", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_qrtz_job_details", x => new { x.sched_name, x.job_name, x.job_group });
            });

        migrationBuilder.CreateTable(
            name: "qrtz_locks",
            schema: "public",
            columns: table => new
            {
                sched_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                lock_name = table.Column<string>(type: "text", maxLength: 256, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_qrtz_locks", x => new { x.sched_name, x.lock_name });
            });

        migrationBuilder.CreateTable(
            name: "qrtz_misfire_history",
            schema: "public",
            columns: table => new
            {
                sched_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                entry_id = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                instance_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_group = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                job_name = table.Column<string>(type: "text", maxLength: 256, nullable: true),
                job_group = table.Column<string>(type: "text", maxLength: 256, nullable: true),
                misfire_time = table.Column<long>(type: "bigint", nullable: false),
                sched_time = table.Column<long>(type: "bigint", nullable: true),
                reason = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_qrtz_misfire_history", x => new { x.sched_name, x.entry_id });
            });

        migrationBuilder.CreateTable(
            name: "qrtz_paused_job_grps",
            schema: "public",
            columns: table => new
            {
                sched_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                job_group = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                pause_reason = table.Column<string>(type: "varchar(250)", maxLength: 256, nullable: true),
                paused_by = table.Column<string>(type: "varchar(200)", maxLength: 256, nullable: true),
                paused_at = table.Column<long>(type: "bigint", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_qrtz_paused_job_grps", x => new { x.sched_name, x.job_group });
            });

        migrationBuilder.CreateTable(
            name: "qrtz_paused_trigger_grps",
            schema: "public",
            columns: table => new
            {
                sched_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_group = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                pause_reason = table.Column<string>(type: "varchar(250)", maxLength: 256, nullable: true),
                paused_by = table.Column<string>(type: "varchar(200)", maxLength: 256, nullable: true),
                paused_at = table.Column<long>(type: "bigint", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_qrtz_paused_trigger_grps", x => new { x.sched_name, x.trigger_group });
            });

        migrationBuilder.CreateTable(
            name: "qrtz_scheduler_state",
            schema: "public",
            columns: table => new
            {
                sched_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                instance_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                last_checkin_time = table.Column<long>(type: "bigint", nullable: false),
                checkin_interval = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_qrtz_scheduler_state", x => new { x.sched_name, x.instance_name });
            });

        migrationBuilder.CreateTable(
            name: "SystemAiConfigurations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SystemPrompt = table.Column<string>(type: "character varying(16384)", maxLength: 16384, nullable: false),
                ModelName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SystemAiConfigurations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "qrtz_triggers",
            schema: "public",
            columns: table => new
            {
                sched_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_group = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                job_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                job_group = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                description = table.Column<string>(type: "text", maxLength: 256, nullable: true),
                next_fire_time = table.Column<long>(type: "bigint", nullable: true),
                prev_fire_time = table.Column<long>(type: "bigint", nullable: true),
                priority = table.Column<int>(type: "integer", nullable: true),
                trigger_state = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_type = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                start_time = table.Column<long>(type: "bigint", nullable: false),
                end_time = table.Column<long>(type: "bigint", nullable: true),
                misfire_orig_fire_time = table.Column<long>(type: "bigint", nullable: true),
                execution_group = table.Column<string>(type: "varchar(200)", maxLength: 256, nullable: true),
                preferred_node = table.Column<string>(type: "varchar(200)", maxLength: 256, nullable: true),
                preferred_node_auto = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                retry_policy = table.Column<string>(type: "varchar(250)", maxLength: 256, nullable: true),
                retry_attempt = table.Column<int>(type: "integer", nullable: true),
                continues_trigger_name = table.Column<string>(type: "text", maxLength: 256, nullable: true),
                continues_trigger_group = table.Column<string>(type: "text", maxLength: 256, nullable: true),
                continuation_condition = table.Column<int>(type: "integer", nullable: true),
                overlap_policy = table.Column<int>(type: "integer", nullable: true),
                pause_reason = table.Column<string>(type: "varchar(250)", maxLength: 256, nullable: true),
                paused_by = table.Column<string>(type: "varchar(200)", maxLength: 256, nullable: true),
                paused_at = table.Column<long>(type: "bigint", nullable: true),
                calendar_name = table.Column<string>(type: "text", maxLength: 256, nullable: true),
                misfire_instr = table.Column<short>(type: "smallint", nullable: true),
                job_data = table.Column<byte[]>(type: "bytea", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_qrtz_triggers", x => new { x.sched_name, x.trigger_name, x.trigger_group });
                table.ForeignKey(
                    name: "FK_qrtz_triggers_qrtz_job_details_sched_name_job_name_job_group",
                    columns: x => new { x.sched_name, x.job_name, x.job_group },
                    principalSchema: "public",
                    principalTable: "qrtz_job_details",
                    principalColumns: new[] { "sched_name", "job_name", "job_group" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "qrtz_blob_triggers",
            schema: "public",
            columns: table => new
            {
                sched_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_group = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                blob_data = table.Column<byte[]>(type: "bytea", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_qrtz_blob_triggers", x => new { x.sched_name, x.trigger_name, x.trigger_group });
                table.ForeignKey(
                    name: "FK_qrtz_blob_triggers_qrtz_triggers_sched_name_trigger_name_tr~",
                    columns: x => new { x.sched_name, x.trigger_name, x.trigger_group },
                    principalSchema: "public",
                    principalTable: "qrtz_triggers",
                    principalColumns: new[] { "sched_name", "trigger_name", "trigger_group" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "qrtz_cron_triggers",
            schema: "public",
            columns: table => new
            {
                sched_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_group = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                cron_expression = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                time_zone_id = table.Column<string>(type: "text", maxLength: 256, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_qrtz_cron_triggers", x => new { x.sched_name, x.trigger_name, x.trigger_group });
                table.ForeignKey(
                    name: "FK_qrtz_cron_triggers_qrtz_triggers_sched_name_trigger_name_tr~",
                    columns: x => new { x.sched_name, x.trigger_name, x.trigger_group },
                    principalSchema: "public",
                    principalTable: "qrtz_triggers",
                    principalColumns: new[] { "sched_name", "trigger_name", "trigger_group" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "qrtz_simple_triggers",
            schema: "public",
            columns: table => new
            {
                sched_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_group = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                repeat_count = table.Column<long>(type: "bigint", nullable: false),
                repeat_interval = table.Column<long>(type: "bigint", nullable: false),
                times_triggered = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_qrtz_simple_triggers", x => new { x.sched_name, x.trigger_name, x.trigger_group });
                table.ForeignKey(
                    name: "FK_qrtz_simple_triggers_qrtz_triggers_sched_name_trigger_name_~",
                    columns: x => new { x.sched_name, x.trigger_name, x.trigger_group },
                    principalSchema: "public",
                    principalTable: "qrtz_triggers",
                    principalColumns: new[] { "sched_name", "trigger_name", "trigger_group" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "qrtz_simprop_triggers",
            schema: "public",
            columns: table => new
            {
                sched_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_name = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                trigger_group = table.Column<string>(type: "text", maxLength: 256, nullable: false),
                str_prop_1 = table.Column<string>(type: "text", maxLength: 256, nullable: true),
                str_prop_2 = table.Column<string>(type: "text", maxLength: 256, nullable: true),
                str_prop_3 = table.Column<string>(type: "text", maxLength: 256, nullable: true),
                int_prop_1 = table.Column<int>(type: "integer", nullable: true),
                int_prop_2 = table.Column<int>(type: "integer", nullable: true),
                long_prop_1 = table.Column<long>(type: "bigint", nullable: true),
                long_prop_2 = table.Column<long>(type: "bigint", nullable: true),
                dec_prop_1 = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                dec_prop_2 = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                bool_prop_1 = table.Column<bool>(type: "bool", nullable: true),
                bool_prop_2 = table.Column<bool>(type: "bool", nullable: true),
                time_zone_id = table.Column<string>(type: "text", maxLength: 256, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_qrtz_simprop_triggers", x => new { x.sched_name, x.trigger_name, x.trigger_group });
                table.ForeignKey(
                    name: "FK_qrtz_simprop_triggers_qrtz_triggers_sched_name_trigger_name~",
                    columns: x => new { x.sched_name, x.trigger_name, x.trigger_group },
                    principalSchema: "public",
                    principalTable: "qrtz_triggers",
                    principalColumns: new[] { "sched_name", "trigger_name", "trigger_group" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Addresses",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                AddressLine = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                City = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                State = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Zip = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Country = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Lat = table.Column<double>(type: "double precision", nullable: true),
                Long = table.Column<double>(type: "double precision", nullable: true),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Addresses", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AgentSessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                TotalTokens = table.Column<int>(type: "integer", nullable: false),
                MessageCount = table.Column<int>(type: "integer", nullable: false),
                Messages = table.Column<string>(type: "jsonb", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AgentSessions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AnnouncementAudienceGroups",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AnnouncementId = table.Column<Guid>(type: "uuid", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                TargetSubordinatesOnly = table.Column<bool>(type: "boolean", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AnnouncementAudienceGroups", x => x.Id);
                table.UniqueConstraint("AK_AnnouncementAudienceGroups_Id_AnnouncementId_OrganizationId", x => new { x.Id, x.AnnouncementId, x.OrganizationId });
            });

        migrationBuilder.CreateTable(
            name: "AnnouncementBranchTargets",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AudienceGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                AnnouncementId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AnnouncementBranchTargets", x => x.Id);
                table.ForeignKey(
                    name: "FK_AnnouncementBranchTargets_AnnouncementAudienceGroups_Audien~",
                    columns: x => new { x.AudienceGroupId, x.AnnouncementId, x.OrganizationId },
                    principalTable: "AnnouncementAudienceGroups",
                    principalColumns: new[] { "Id", "AnnouncementId", "OrganizationId" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AnnouncementDepartmentTargets",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AudienceGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                AnnouncementId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AnnouncementDepartmentTargets", x => x.Id);
                table.ForeignKey(
                    name: "FK_AnnouncementDepartmentTargets_AnnouncementAudienceGroups_Au~",
                    columns: x => new { x.AudienceGroupId, x.AnnouncementId, x.OrganizationId },
                    principalTable: "AnnouncementAudienceGroups",
                    principalColumns: new[] { "Id", "AnnouncementId", "OrganizationId" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AnnouncementDesignationTargets",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AudienceGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                AnnouncementId = table.Column<Guid>(type: "uuid", nullable: false),
                DesignationId = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AnnouncementDesignationTargets", x => x.Id);
                table.ForeignKey(
                    name: "FK_AnnouncementDesignationTargets_AnnouncementAudienceGroups_A~",
                    columns: x => new { x.AudienceGroupId, x.AnnouncementId, x.OrganizationId },
                    principalTable: "AnnouncementAudienceGroups",
                    principalColumns: new[] { "Id", "AnnouncementId", "OrganizationId" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AnnouncementReceipts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AnnouncementId = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                ReadAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                AcknowledgedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AnnouncementReceipts", x => x.Id);
                table.CheckConstraint("CK_AnnouncementReceipt_Read", "\"AcknowledgedAt\" IS NULL OR \"ReadAt\" IS NOT NULL");
            });

        migrationBuilder.CreateTable(
            name: "Announcements",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AuthorEmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Content = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: false),
                Priority = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                PinnedUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                ScheduledFor = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                PublicationFailure = table.Column<string>(type: "text", nullable: true),
                ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                RequiresAcknowledgment = table.Column<bool>(type: "boolean", nullable: false),
                TargetAllEmployees = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Announcements", x => x.Id);
                table.CheckConstraint("CK_Announcement_Expiry", "\"ExpiresAt\" IS NULL OR \"PublishedAt\" IS NULL OR \"ExpiresAt\" > \"PublishedAt\"");
                table.CheckConstraint("CK_Announcement_Publication", "\"Status\" <> 'Published' OR \"PublishedAt\" IS NOT NULL");
                table.CheckConstraint("CK_Announcement_Schedule", "\"Status\" <> 'Scheduled' OR \"ScheduledFor\" IS NOT NULL");
            });

        migrationBuilder.CreateTable(
            name: "ApprovalConfigurations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RequestType = table.Column<int>(type: "integer", nullable: false),
                RequireSupervisors = table.Column<bool>(type: "boolean", nullable: false),
                SupervisorFilter = table.Column<int>(type: "integer", nullable: true),
                RequireParentDesignation = table.Column<bool>(type: "boolean", nullable: false),
                AdditionalApproverEmployeeIds = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ApprovalConfigurations", x => x.Id);
                table.CheckConstraint("CK_ApprovalConfiguration_OneScope", "num_nonnulls(\"EmployeeId\", \"DepartmentId\", \"BranchId\") <= 1");
            });

        migrationBuilder.CreateTable(
            name: "ApprovalRounds",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RequestType = table.Column<int>(type: "integer", nullable: false),
                TargetRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                Purpose = table.Column<int>(type: "integer", nullable: false),
                Number = table.Column<int>(type: "integer", nullable: false),
                IsCurrent = table.Column<bool>(type: "boolean", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                ConfigurationSnapshot = table.Column<string>(type: "jsonb", nullable: false),
                TermsFixed = table.Column<bool>(type: "boolean", nullable: false),
                ApprovedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                ApprovedLastWorkingDay = table.Column<DateOnly>(type: "date", nullable: true),
                WaiveNoticeShortfall = table.Column<bool>(type: "boolean", nullable: false),
                OverrideActorEmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                OverrideReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                LeaveRequestId = table.Column<Guid>(type: "uuid", nullable: true),
                WfhRequestId = table.Column<Guid>(type: "uuid", nullable: true),
                RegularizationRequestId = table.Column<Guid>(type: "uuid", nullable: true),
                ReimbursementClaimId = table.Column<Guid>(type: "uuid", nullable: true),
                ResignationRequestId = table.Column<Guid>(type: "uuid", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ApprovalRounds", x => x.Id);
                table.CheckConstraint("CK_ApprovalRound_Parent", "\"RequestType\" BETWEEN 0 AND 4 AND num_nonnulls(\"LeaveRequestId\", \"WfhRequestId\", \"RegularizationRequestId\", \"ReimbursementClaimId\", \"ResignationRequestId\") = 1 AND CASE \"RequestType\" WHEN 0 THEN \"LeaveRequestId\" WHEN 1 THEN \"WfhRequestId\" WHEN 2 THEN \"RegularizationRequestId\" WHEN 3 THEN \"ReimbursementClaimId\" WHEN 4 THEN \"ResignationRequestId\" END = \"TargetRequestId\"");
            });

        migrationBuilder.CreateTable(
            name: "AttendancePolicies",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FullDayHours = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                HalfDayHours = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                OvertimeHours = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                AllowedPunchMethods = table.Column<int>(type: "integer", nullable: false),
                RequireLocationVerification = table.Column<bool>(type: "boolean", nullable: false),
                AllowEmployeeRegularization = table.Column<bool>(type: "boolean", nullable: false),
                TrackingMode = table.Column<string>(type: "text", nullable: false),
                LocationPingIntervalMinutes = table.Column<int>(type: "integer", nullable: true),
                AutoCheckoutOnMissingPings = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AttendancePolicies", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AttendanceRegularizationRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SessionId = table.Column<Guid>(type: "uuid", nullable: true),
                OriginalSessionConcurrencyToken = table.Column<long>(type: "bigint", nullable: true),
                ResultingSessionId = table.Column<Guid>(type: "uuid", nullable: true),
                EligibilityDeadlineAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                CheckIn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                CheckOut = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Timezone = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                ReasonType = table.Column<string>(type: "text", nullable: false),
                Reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                ApprovedById = table.Column<Guid>(type: "uuid", nullable: true),
                ApprovedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                RejectedById = table.Column<Guid>(type: "uuid", nullable: true),
                RejectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                RejectedReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AttendanceRegularizationRequests", x => x.Id);
                table.CheckConstraint("CK_Regularization_CheckOut", "\"CheckOut\" IS NULL OR \"CheckOut\" > \"CheckIn\"");
            });

        migrationBuilder.CreateTable(
            name: "AttendanceSessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Timezone = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                CheckIn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                CheckOut = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                TotalMinutes = table.Column<int>(type: "integer", nullable: true),
                CheckInLocation = table.Column<Point>(type: "geometry", nullable: true),
                CheckOutLocation = table.Column<Point>(type: "geometry", nullable: true),
                RoutePings = table.Column<string>(type: "jsonb", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AttendanceSessions", x => x.Id);
                table.UniqueConstraint("AK_AttendanceSessions_Id_OrganizationId", x => new { x.Id, x.OrganizationId });
            });

        migrationBuilder.CreateTable(
            name: "AuditLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: true),
                ActionType = table.Column<int>(type: "integer", nullable: false),
                Summary = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EntityId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EntityType = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Changes = table.Column<string>(type: "jsonb", maxLength: 256, nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BankDetails",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                BankName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                AccountNumber = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                BankRoutingCode = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                NationalTaxId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BankDetails", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BenefitComponents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BenefitName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                BenefitPlan = table.Column<string>(type: "text", nullable: false),
                BenefitCategory = table.Column<string>(type: "text", nullable: false),
                IsPreTax = table.Column<bool>(type: "boolean", nullable: false),
                IsOneTime = table.Column<bool>(type: "boolean", nullable: false),
                IsProRata = table.Column<bool>(type: "boolean", nullable: false),
                IsSuperannuationBenefit = table.Column<bool>(type: "boolean", nullable: false),
                IsIncludedInCtc = table.Column<bool>(type: "boolean", nullable: false),
                IsIncludedInSalaryStructure = table.Column<bool>(type: "boolean", nullable: false),
                TaxExemptionSubType = table.Column<string>(type: "text", nullable: false),
                TaxExemptSection = table.Column<string>(type: "text", nullable: false),
                CanAllowEmployerContribution = table.Column<bool>(type: "boolean", nullable: false),
                CanAllowEmployeeContribution = table.Column<bool>(type: "boolean", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BenefitComponents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BranchCronExecutions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                LastExecutedDate = table.Column<DateOnly>(type: "date", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BranchCronExecutions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BranchDocumentRequirements",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                IsMandatory = table.Column<bool>(type: "boolean", nullable: false),
                AllowedFileTypes = table.Column<int>(type: "integer", nullable: false),
                MaxFileSizeMb = table.Column<int>(type: "integer", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BranchDocumentRequirements", x => x.Id);
                table.CheckConstraint("CK_DocumentRequirement_Limits", "\"MaxFileSizeMb\" BETWEEN 1 AND 20 AND \"AllowedFileTypes\" BETWEEN 1 AND 3");
            });

        migrationBuilder.CreateTable(
            name: "BranchEmployeeCodeSequences",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                LastSequenceNumber = table.Column<int>(type: "integer", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BranchEmployeeCodeSequences", x => x.Id);
                table.UniqueConstraint("AK_BranchEmployeeCodeSequences_BranchId", x => x.BranchId);
            });

        migrationBuilder.CreateTable(
            name: "Branches",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Code = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                IsHq = table.Column<bool>(type: "boolean", nullable: false),
                Timezone = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Currency = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                WorkWeekProfileId = table.Column<Guid>(type: "uuid", nullable: true),
                EmployeeCodePattern = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false, defaultValue: "{BRANCH_CODE}-{SEQ:4}"),
                NotificationOverrides = table.Column<string>(type: "jsonb", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Branches", x => x.Id);
                table.UniqueConstraint("AK_Branches_Id_OrganizationId", x => new { x.Id, x.OrganizationId });
            });

        migrationBuilder.CreateTable(
            name: "EarnedLeaveBenefitSchedules",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                InheritOrganization = table.Column<bool>(type: "boolean", nullable: false),
                JoiningGrantDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                CreditDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                CreditFrequency = table.Column<string>(type: "text", nullable: false),
                EligibilityAfterDays = table.Column<int>(type: "integer", nullable: false),
                FirstCredit = table.Column<string>(type: "text", nullable: false),
                LeaveYearStartMonth = table.Column<int>(type: "integer", nullable: false),
                MaxBalanceDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                CarryForwardDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                AllowOrganizationEncashment = table.Column<bool>(type: "boolean", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EarnedLeaveBenefitSchedules", x => x.Id);
                table.ForeignKey(
                    name: "FK_EarnedLeaveBenefitSchedules_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "OnboardingTemplates",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Type = table.Column<int>(type: "integer", nullable: false),
                SubjectTemplate = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                BodyTemplate = table.Column<string>(type: "character varying(100000)", maxLength: 100000, nullable: false),
                IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OnboardingTemplates", x => x.Id);
                table.ForeignKey(
                    name: "FK_OnboardingTemplates_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CandidateDocuments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CandidateOnboardingId = table.Column<Guid>(type: "uuid", nullable: false),
                RequirementId = table.Column<Guid>(type: "uuid", nullable: false),
                FileId = table.Column<Guid>(type: "uuid", nullable: false),
                IsCurrent = table.Column<bool>(type: "boolean", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                RejectionReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                VerifiedById = table.Column<Guid>(type: "uuid", nullable: true),
                VerifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CandidateDocuments", x => x.Id);
                table.ForeignKey(
                    name: "FK_CandidateDocuments_BranchDocumentRequirements_RequirementId",
                    column: x => x.RequirementId,
                    principalTable: "BranchDocumentRequirements",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CandidateOnboardings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DesignationId = table.Column<Guid>(type: "uuid", nullable: true),
                ShiftId = table.Column<Guid>(type: "uuid", nullable: true),
                WorkWeekProfileId = table.Column<Guid>(type: "uuid", nullable: true),
                FirstName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                LastName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                Phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                Details = table.Column<string>(type: "jsonb", nullable: false),
                OfferedAnnualCtc = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                SalaryComponents = table.Column<string>(type: "jsonb", nullable: false),
                AdditionalSalaryLines = table.Column<string>(type: "jsonb", nullable: false),
                SalaryBreakdown = table.Column<string>(type: "jsonb", nullable: false),
                ProposedJoiningDate = table.Column<DateOnly>(type: "date", nullable: false),
                OfferTemplateId = table.Column<Guid>(type: "uuid", nullable: true),
                JoiningTemplateId = table.Column<Guid>(type: "uuid", nullable: true),
                RoleAssignments = table.Column<string>(type: "jsonb", nullable: false),
                Supervisors = table.Column<string>(type: "jsonb", nullable: false),
                CustomEmployeeCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                MagicTokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                TokenExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Status = table.Column<int>(type: "integer", nullable: false),
                OfferSentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OfferAcceptedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OfferRevokedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                RevokeReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                DetailsSubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                JoiningLetterSentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OnboardedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                ConvertedEmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                InvitationId = table.Column<Guid>(type: "uuid", nullable: true),
                ConversionStatus = table.Column<int>(type: "integer", nullable: false),
                Handoff = table.Column<string>(type: "jsonb", nullable: true),
                CreatedById = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CandidateOnboardings", x => x.Id);
                table.ForeignKey(
                    name: "FK_CandidateOnboardings_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_CandidateOnboardings_OnboardingTemplates_JoiningTemplateId",
                    column: x => x.JoiningTemplateId,
                    principalTable: "OnboardingTemplates",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_CandidateOnboardings_OnboardingTemplates_OfferTemplateId",
                    column: x => x.OfferTemplateId,
                    principalTable: "OnboardingTemplates",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CandidatePortalActivities",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CandidateOnboardingId = table.Column<Guid>(type: "uuid", nullable: false),
                LastAccessedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CandidatePortalActivities", x => x.Id);
                table.ForeignKey(
                    name: "FK_CandidatePortalActivities_CandidateOnboardings_CandidateOnb~",
                    column: x => x.CandidateOnboardingId,
                    principalTable: "CandidateOnboardings",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "OnboardingDispatches",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CandidateOnboardingId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<int>(type: "integer", nullable: false),
                ProtectedPayload = table.Column<string>(type: "character varying(1000000)", maxLength: 1000000, nullable: false),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                NextAttemptAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                LastError = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OnboardingDispatches", x => x.Id);
                table.ForeignKey(
                    name: "FK_OnboardingDispatches_CandidateOnboardings_CandidateOnboardi~",
                    column: x => x.CandidateOnboardingId,
                    principalTable: "CandidateOnboardings",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Contacts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                TargetOrganizationId = table.Column<Guid>(type: "uuid", nullable: true),
                Phone = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                AlternatePhone = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Contacts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "DailyProductivityLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                TotalTrackedSeconds = table.Column<int>(type: "integer", nullable: false),
                TotalIdleSeconds = table.Column<int>(type: "integer", nullable: false),
                AppUsage = table.Column<string>(type: "jsonb", nullable: false),
                IdlePeriods = table.Column<string>(type: "jsonb", nullable: false),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DailyProductivityLogs", x => x.Id);
                table.ForeignKey(
                    name: "FK_DailyProductivityLogs_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DeductionComponents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DeductionName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DeductionType = table.Column<string>(type: "text", nullable: false),
                IsRecurring = table.Column<bool>(type: "boolean", nullable: false),
                IsPreTax = table.Column<bool>(type: "boolean", nullable: false),
                IsUserConfigurable = table.Column<bool>(type: "boolean", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DeductionComponents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Departments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Departments", x => x.Id);
                table.UniqueConstraint("AK_Departments_Id_BranchId_OrganizationId", x => new { x.Id, x.BranchId, x.OrganizationId });
                table.UniqueConstraint("AK_Departments_Id_OrganizationId", x => new { x.Id, x.OrganizationId });
                table.ForeignKey(
                    name: "FK_Departments_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Designations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: false),
                ParentDesignationId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Designations", x => x.Id);
                table.ForeignKey(
                    name: "FK_Designations_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Designations_Designations_ParentDesignationId",
                    column: x => x.ParentDesignationId,
                    principalTable: "Designations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "EarnedLeaveBenefitCheckpoints",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                ProcessedThrough = table.Column<DateOnly>(type: "date", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EarnedLeaveBenefitCheckpoints", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EarnedLeaveCoverages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DesignationId = table.Column<Guid>(type: "uuid", nullable: true),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                Regime = table.Column<string>(type: "text", nullable: false),
                AppropriateGovernment = table.Column<string>(type: "text", nullable: true),
                OshWorkerCategory = table.Column<string>(type: "text", nullable: true),
                ApprovedOshRounding = table.Column<string>(type: "text", nullable: true),
                AutoPost = table.Column<bool>(type: "boolean", nullable: false),
                CombinedTreatment = table.Column<string>(type: "text", nullable: true),
                ReviewedTamilNaduServiceStart = table.Column<DateOnly>(type: "date", nullable: true),
                ApprovalReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EarnedLeaveCoverages", x => x.Id);
                table.CheckConstraint("CK_EarnedLeaveCoverage_Selector", "\"EmployeeId\" IS NULL OR \"DesignationId\" IS NULL");
                table.ForeignKey(
                    name: "FK_EarnedLeaveCoverages_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_EarnedLeaveCoverages_Designations_DesignationId",
                    column: x => x.DesignationId,
                    principalTable: "Designations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "EarnedLeaveDayFacts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Revision = table.Column<int>(type: "integer", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                Evidence = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                ReviewedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EarnedLeaveDayFacts", x => x.Id);
                table.ForeignKey(
                    name: "FK_EarnedLeaveDayFacts_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EarningComponents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DisplayName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                EarningType = table.Column<string>(type: "text", nullable: false),
                ValueType = table.Column<string>(type: "text", nullable: false),
                IsFormulaBasedCalculationSupported = table.Column<bool>(type: "boolean", nullable: false),
                FormulaBasedOn = table.Column<string[]>(type: "text[]", nullable: false),
                CalculationFormula = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                IsProRata = table.Column<bool>(type: "boolean", nullable: false),
                IsIncludedInCtc = table.Column<bool>(type: "boolean", nullable: false),
                IsIncludedInSalaryStructure = table.Column<bool>(type: "boolean", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                IsFbpComponent = table.Column<bool>(type: "boolean", nullable: false),
                IsVariable = table.Column<bool>(type: "boolean", nullable: false),
                IsIncludedInEpf = table.Column<bool>(type: "boolean", nullable: false),
                EpfInclusionType = table.Column<string>(type: "text", nullable: false),
                IsIncludedInEsi = table.Column<bool>(type: "boolean", nullable: false),
                IsTaxable = table.Column<bool>(type: "boolean", nullable: false),
                ShowInPayslip = table.Column<bool>(type: "boolean", nullable: false),
                CanCalculateTaxWithoutProjection = table.Column<bool>(type: "boolean", nullable: false),
                IsOptIn = table.Column<bool>(type: "boolean", nullable: false),
                IsUserConfigurable = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EarningComponents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EmployeeAssignments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                LeaveBalancesSyncedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DesignationId = table.Column<Guid>(type: "uuid", nullable: true),
                ShiftId = table.Column<Guid>(type: "uuid", nullable: true),
                WorkWeekProfileId = table.Column<Guid>(type: "uuid", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmployeeAssignments", x => x.Id);
                table.CheckConstraint("CK_Assignment_Dates", "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" > \"EffectiveFrom\"");
                table.ForeignKey(
                    name: "FK_EmployeeAssignments_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EmployeeAssignments_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EmployeeAssignments_Designations_DesignationId",
                    column: x => x.DesignationId,
                    principalTable: "Designations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "EmployeeFbpDeclarations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RejectionReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                Status = table.Column<string>(type: "text", nullable: false),
                TotalFbpPool = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                TotalAllocated = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Allocations = table.Column<string>(type: "jsonb", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                FiscalPeriod_EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                FiscalPeriod_StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmployeeFbpDeclarations", x => x.Id);
                table.ForeignKey(
                    name: "FK_EmployeeFbpDeclarations_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EmployeeFbpDeclarations_Departments_DepartmentId_Organizati~",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Employees",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                Status = table.Column<string>(type: "text", nullable: false),
                JoinedAt = table.Column<DateOnly>(type: "date", nullable: false),
                ExitDate = table.Column<DateOnly>(type: "date", nullable: true),
                NumberOfChildren = table.Column<int>(type: "integer", nullable: false),
                IsSpeciallyAbled = table.Column<bool>(type: "boolean", nullable: false),
                DateOfBirth = table.Column<DateOnly>(type: "date", nullable: true),
                Gender = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                MaritalStatus = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmergencyContactName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmergencyContactPhone = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                NotificationPreferences = table.Column<string>(type: "jsonb", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Employees", x => x.Id);
                table.UniqueConstraint("AK_Employees_Id_OrganizationId", x => new { x.Id, x.OrganizationId });
            });

        migrationBuilder.CreateTable(
            name: "EmployeeSupervisors",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                SupervisorId = table.Column<Guid>(type: "uuid", nullable: false),
                Type = table.Column<string>(type: "text", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmployeeSupervisors", x => x.Id);
                table.CheckConstraint("CK_EmployeeSupervisor_NotSelf", "\"EmployeeId\" <> \"SupervisorId\"");
                table.ForeignKey(
                    name: "FK_EmployeeSupervisors_Employees_EmployeeId_OrganizationId",
                    columns: x => new { x.EmployeeId, x.OrganizationId },
                    principalTable: "Employees",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EmployeeSupervisors_Employees_SupervisorId_OrganizationId",
                    columns: x => new { x.SupervisorId, x.OrganizationId },
                    principalTable: "Employees",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "InAppNotifications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                EventType = table.Column<string>(type: "text", nullable: false),
                Category = table.Column<string>(type: "text", nullable: false),
                Priority = table.Column<string>(type: "text", nullable: false),
                Title = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Body = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                ActionUrl = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                EntityType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                EntityId = table.Column<Guid>(type: "uuid", nullable: true),
                ActorEmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                MetadataJson = table.Column<string>(type: "jsonb", nullable: true),
                DeduplicationKey = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                SeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                ReadAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                ArchivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InAppNotifications", x => x.Id);
                table.ForeignKey(
                    name: "FK_InAppNotifications_Employees_ActorEmployeeId_OrganizationId",
                    columns: x => new { x.ActorEmployeeId, x.OrganizationId },
                    principalTable: "Employees",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_InAppNotifications_Employees_EmployeeId_OrganizationId",
                    columns: x => new { x.EmployeeId, x.OrganizationId },
                    principalTable: "Employees",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "OshLeaveRegisterEntries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                Year = table.Column<int>(type: "integer", nullable: false),
                Revision = table.Column<int>(type: "integer", nullable: false),
                ReviewedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                RecordJson = table.Column<string>(type: "jsonb", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OshLeaveRegisterEntries", x => x.Id);
                table.ForeignKey(
                    name: "FK_OshLeaveRegisterEntries_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_OshLeaveRegisterEntries_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RequestApprovalSteps",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ApprovalRoundId = table.Column<Guid>(type: "uuid", nullable: false),
                ApproverEmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                ApproverName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DesignationTitle = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Source = table.Column<int>(type: "integer", nullable: false),
                ApproverTitle = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                DecisionAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DecisionActorEmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                Comments = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RequestApprovalSteps", x => x.Id);
                table.ForeignKey(
                    name: "FK_RequestApprovalSteps_ApprovalRounds_ApprovalRoundId",
                    column: x => x.ApprovalRoundId,
                    principalTable: "ApprovalRounds",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RequestApprovalSteps_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RequestApprovalSteps_Departments_DepartmentId_OrganizationId",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RequestApprovalSteps_Employees_ApproverEmployeeId",
                    column: x => x.ApproverEmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StatutoryLeaveLots",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                CoverageId = table.Column<Guid>(type: "uuid", nullable: false),
                SourceRegime = table.Column<string>(type: "text", nullable: true),
                SharedTamilNaduPeriodStart = table.Column<DateOnly>(type: "date", nullable: true),
                SharedTamilNaduCreditedDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                SharedFromLotId = table.Column<Guid>(type: "uuid", nullable: true),
                SharedTransferredDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                AvailableFrom = table.Column<DateOnly>(type: "date", nullable: false),
                AssessmentThrough = table.Column<DateOnly>(type: "date", nullable: false),
                ReviewReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                ReviewedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                CalculationJson = table.Column<string>(type: "jsonb", maxLength: 256, nullable: false),
                GrantedDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                WithheldAtAccumulationLimit = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                RemainingDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                ReservedDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PayableDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PayableReservedDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                ProtectedRefusal = table.Column<bool>(type: "boolean", nullable: false),
                RefusedRequestId = table.Column<Guid>(type: "uuid", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StatutoryLeaveLots", x => x.Id);
                table.CheckConstraint("CK_StatutoryLeaveLots_Days", "\"GrantedDays\" >= 0 AND \"WithheldAtAccumulationLimit\" >= 0 AND \"RemainingDays\" >= \"ReservedDays\" AND \"ReservedDays\" >= 0 AND \"PayableDays\" >= \"PayableReservedDays\" AND \"PayableReservedDays\" >= 0");
                table.CheckConstraint("CK_StatutoryLeaveLots_Shared", "\"SharedTamilNaduCreditedDays\" >= 0 AND \"SharedTransferredDays\" >= 0 AND (\"SharedTamilNaduPeriodStart\" IS NOT NULL OR (\"SharedTamilNaduCreditedDays\" = 0 AND \"SharedTransferredDays\" = 0))");
                table.ForeignKey(
                    name: "FK_StatutoryLeaveLots_EarnedLeaveCoverages_CoverageId",
                    column: x => x.CoverageId,
                    principalTable: "EarnedLeaveCoverages",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StatutoryLeaveLots_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StatutoryLeaveLots_StatutoryLeaveLots_SharedFromLotId",
                    column: x => x.SharedFromLotId,
                    principalTable: "StatutoryLeaveLots",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StatutoryLeaveReviewIssues",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                AssessmentYear = table.Column<int>(type: "integer", nullable: false),
                Regime = table.Column<string>(type: "text", nullable: true),
                Through = table.Column<DateOnly>(type: "date", nullable: false),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                ResolvedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StatutoryLeaveReviewIssues", x => x.Id);
                table.ForeignKey(
                    name: "FK_StatutoryLeaveReviewIssues_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StatutoryLeaveReviewIssues_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WfhBalances",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                Period = table.Column<string>(type: "text", nullable: false),
                PeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                PeriodEnd = table.Column<DateOnly>(type: "date", nullable: false),
                AllottedDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                AdjustmentDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                UsedDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PendingDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WfhBalances", x => x.Id);
                table.ForeignKey(
                    name: "FK_WfhBalances_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WfhRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                TotalDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                IsHalfDay = table.Column<bool>(type: "boolean", nullable: false),
                Reason = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                ApprovedById = table.Column<Guid>(type: "uuid", nullable: true),
                ApprovedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                RejectedById = table.Column<Guid>(type: "uuid", nullable: true),
                RejectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                RejectedReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WfhRequests", x => x.Id);
                table.ForeignKey(
                    name: "FK_WfhRequests_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WfhRequests_Departments_DepartmentId_OrganizationId",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WfhRequests_Employees_ApprovedById",
                    column: x => x.ApprovedById,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WfhRequests_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WfhRequests_Employees_RejectedById",
                    column: x => x.RejectedById,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StatutoryLeaveCorrections",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LotId = table.Column<Guid>(type: "uuid", nullable: false),
                ReviewedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                Days = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StatutoryLeaveCorrections", x => x.Id);
                table.CheckConstraint("CK_StatutoryLeaveCorrections_Days", "\"Days\" > 0");
                table.ForeignKey(
                    name: "FK_StatutoryLeaveCorrections_StatutoryLeaveLots_LotId",
                    column: x => x.LotId,
                    principalTable: "StatutoryLeaveLots",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WfhRequestAllocations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                WfhRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                WfhBalanceId = table.Column<Guid>(type: "uuid", nullable: false),
                Days = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WfhRequestAllocations", x => x.Id);
                table.ForeignKey(
                    name: "FK_WfhRequestAllocations_WfhBalances_WfhBalanceId",
                    column: x => x.WfhBalanceId,
                    principalTable: "WfhBalances",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WfhRequestAllocations_WfhRequests_WfhRequestId",
                    column: x => x.WfhRequestId,
                    principalTable: "WfhRequests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "EmployeeSeparations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UpdatedById = table.Column<Guid>(type: "uuid", nullable: true),
                SeparationType = table.Column<string>(type: "text", nullable: false),
                NoticeDate = table.Column<DateOnly>(type: "date", nullable: true),
                LastWorkingDay = table.Column<DateOnly>(type: "date", nullable: false),
                Reason = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                Pf = table.Column<bool>(type: "boolean", nullable: false),
                SettlementDone = table.Column<bool>(type: "boolean", nullable: false),
                SettlementDate = table.Column<DateOnly>(type: "date", nullable: true),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmployeeSeparations", x => x.Id);
                table.ForeignKey(
                    name: "FK_EmployeeSeparations_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EmployeeSeparations_Departments_DepartmentId_OrganizationId",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EmployeeSeparations_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EmployeeSeparations_Employees_UpdatedById",
                    column: x => x.UpdatedById,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "EpfConfigurations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RegistrationNumber = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DeductionCycle = table.Column<string>(type: "text", nullable: false),
                ConsiderEarnedSalaryForEpf = table.Column<bool>(type: "boolean", nullable: false),
                IsEmployeeRestrictedBasicEnabled = table.Column<bool>(type: "boolean", nullable: false),
                IsEmployerRestrictedBasicEnabled = table.Column<bool>(type: "boolean", nullable: false),
                CanProRateRestrictedBasic = table.Column<bool>(type: "boolean", nullable: false),
                CanOverrideRestrictedBasic = table.Column<bool>(type: "boolean", nullable: false),
                EpfEmployeeContributionRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                EpfEmployerContributionRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                EpsEmployerContributionRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                EpsSeniorCategoryAge = table.Column<int>(type: "integer", nullable: false),
                EpfEmployerContributionForSeniorCategoryRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                EpsEmployerContributionForSeniorCategoryRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                IsEmployerContributionIncludedCtc = table.Column<bool>(type: "boolean", nullable: false),
                IsEmployerContributionIncludedSalaryStructure = table.Column<bool>(type: "boolean", nullable: false),
                IsAdminChargesIncludedCtc = table.Column<bool>(type: "boolean", nullable: false),
                IsAdminChargesIncludedSalaryStructure = table.Column<bool>(type: "boolean", nullable: false),
                EpfAdminChargesEmployerContributionRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                IsEdliIncludedCtc = table.Column<bool>(type: "boolean", nullable: false),
                IsEdliIncludedSalaryStructure = table.Column<bool>(type: "boolean", nullable: false),
                EdliEmployerContributionRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                CanEnableEdliPfAdminChargesInCtc = table.Column<bool>(type: "boolean", nullable: false),
                CanEnableEdliPfAdminChargesInSalaryStructure = table.Column<bool>(type: "boolean", nullable: false),
                IsSubsidyApplicableForBothContributions = table.Column<bool>(type: "boolean", nullable: false),
                IsEligibleForAbryScheme = table.Column<bool>(type: "boolean", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EpfConfigurations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EsiConfigurations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RegistrationNumber = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DeductionCycle = table.Column<string>(type: "text", nullable: false),
                EmployeeContributionRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                EmployerContributionRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                IsIncludedInCtc = table.Column<bool>(type: "boolean", nullable: false),
                IsIncludedInSalaryStructure = table.Column<bool>(type: "boolean", nullable: false),
                CanEnableEmployerEsiInCtc = table.Column<bool>(type: "boolean", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EsiConfigurations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Files",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RequirementId = table.Column<Guid>(type: "uuid", nullable: true),
                RequirementName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                UploadedById = table.Column<Guid>(type: "uuid", nullable: true),
                Name = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                ContentType = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                SizeInBytes = table.Column<long>(type: "bigint", nullable: false),
                FileType = table.Column<string>(type: "text", nullable: false),
                ObjectKey = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                Purpose = table.Column<string>(type: "text", nullable: false),
                ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                VerificationStatus = table.Column<string>(type: "text", nullable: false),
                VerifiedById = table.Column<Guid>(type: "uuid", nullable: true),
                VerifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                VerificationNotes = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                UploadedByCandidateId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Files", x => x.Id);
                table.ForeignKey(
                    name: "FK_Files_BranchDocumentRequirements_RequirementId",
                    column: x => x.RequirementId,
                    principalTable: "BranchDocumentRequirements",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Files_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Files_CandidateOnboardings_UploadedByCandidateId",
                    column: x => x.UploadedByCandidateId,
                    principalTable: "CandidateOnboardings",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Files_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_Files_Employees_UploadedById",
                    column: x => x.UploadedById,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Files_Employees_VerifiedById",
                    column: x => x.VerifiedById,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "InvestmentDeclarationItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                InvestmentDeclarationId = table.Column<Guid>(type: "uuid", nullable: false),
                SectionCategory = table.Column<string>(type: "text", nullable: false),
                InvestmentType = table.Column<string>(type: "text", nullable: false),
                DeclaredAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                ApprovedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                ProofFileId = table.Column<Guid>(type: "uuid", nullable: true),
                AdditionalDetails = table.Column<string>(type: "jsonb", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InvestmentDeclarationItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_InvestmentDeclarationItems_Files_ProofFileId",
                    column: x => x.ProofFileId,
                    principalTable: "Files",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "InvestmentDeclarations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ReturnReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                TaxRegime = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                SubmittedOn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ReviewedById = table.Column<Guid>(type: "uuid", nullable: true),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                FiscalPeriod_EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                FiscalPeriod_StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InvestmentDeclarations", x => x.Id);
                table.ForeignKey(
                    name: "FK_InvestmentDeclarations_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_InvestmentDeclarations_Departments_DepartmentId_Organizatio~",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_InvestmentDeclarations_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_InvestmentDeclarations_Employees_ReviewedById",
                    column: x => x.ReviewedById,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "InvitationRole",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                InvitationId = table.Column<Guid>(type: "uuid", nullable: false),
                RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                DirectReportsOnly = table.Column<bool>(type: "boolean", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InvitationRole", x => x.Id);
                table.CheckConstraint("CK_InvitationRole_Scope", "(\"DepartmentId\" IS NULL OR \"BranchId\" IS NOT NULL) AND (NOT \"DirectReportsOnly\" OR (\"BranchId\" IS NULL AND \"DepartmentId\" IS NULL))");
                table.ForeignKey(
                    name: "FK_InvitationRole_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_InvitationRole_Departments_DepartmentId_BranchId_Organizati~",
                    columns: x => new { x.DepartmentId, x.BranchId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "BranchId", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Invitations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                FirstName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                LastName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                Token = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                InvitedById = table.Column<Guid>(type: "uuid", nullable: false),
                DesignationId = table.Column<Guid>(type: "uuid", nullable: true),
                ShiftId = table.Column<Guid>(type: "uuid", nullable: true),
                WorkWeekProfileId = table.Column<Guid>(type: "uuid", nullable: true),
                CustomEmployeeCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                JoinedAt = table.Column<DateOnly>(type: "date", nullable: true),
                ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                AcceptedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                RevokedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Invitations", x => x.Id);
                table.ForeignKey(
                    name: "FK_Invitations_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Invitations_Departments_DepartmentId_BranchId_OrganizationId",
                    columns: x => new { x.DepartmentId, x.BranchId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "BranchId", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Invitations_Designations_DesignationId",
                    column: x => x.DesignationId,
                    principalTable: "Designations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "InvitationSupervisor",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                InvitationId = table.Column<Guid>(type: "uuid", nullable: false),
                SupervisorId = table.Column<Guid>(type: "uuid", nullable: false),
                Type = table.Column<string>(type: "text", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InvitationSupervisor", x => x.Id);
                table.ForeignKey(
                    name: "FK_InvitationSupervisor_Employees_SupervisorId",
                    column: x => x.SupervisorId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_InvitationSupervisor_Invitations_InvitationId",
                    column: x => x.InvitationId,
                    principalTable: "Invitations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "LabourWelfareFundConfigurations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                State = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                StateCode = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                EmployeeContributionAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                EmployerContributionAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                DeductionCycle = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LabourWelfareFundConfigurations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "LeaveBalances",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                LeaveType = table.Column<string>(type: "text", nullable: false),
                Balance = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PendingDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                LastAccrualDate = table.Column<DateOnly>(type: "date", nullable: true),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LeaveBalances", x => x.Id);
                table.ForeignKey(
                    name: "FK_LeaveBalances_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "LeavePolicies",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Type = table.Column<string>(type: "text", nullable: false),
                AccrualRate = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Frequency = table.Column<string>(type: "text", nullable: false),
                MaxBalance = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                MaxCarryForward = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                ResetMonth = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LeavePolicies", x => x.Id);
                table.CheckConstraint("CK_LeavePolicies_NoEarned", "\"Type\" <> 'Earned'");
                table.CheckConstraint("CK_LeavePolicies_ResetMonth", "\"ResetMonth\" BETWEEN 1 AND 12");
                table.ForeignKey(
                    name: "FK_LeavePolicies_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "LeaveRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                PartialStartAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                PartialEndAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                TotalDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Reason = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                Type = table.Column<string>(type: "text", nullable: false),
                ProofId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                ApprovedById = table.Column<Guid>(type: "uuid", nullable: true),
                ApprovedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                RejectedById = table.Column<Guid>(type: "uuid", nullable: true),
                RejectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                RejectedReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LeaveRequests", x => x.Id);
                table.ForeignKey(
                    name: "FK_LeaveRequests_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_LeaveRequests_Departments_DepartmentId_OrganizationId",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_LeaveRequests_Employees_ApprovedById",
                    column: x => x.ApprovedById,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_LeaveRequests_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_LeaveRequests_Employees_RejectedById",
                    column: x => x.RejectedById,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_LeaveRequests_Files_ProofId",
                    column: x => x.ProofId,
                    principalTable: "Files",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "RequestDayAllocations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LeaveRequestId = table.Column<Guid>(type: "uuid", nullable: true),
                WfhRequestId = table.Column<Guid>(type: "uuid", nullable: true),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Days = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RequestDayAllocations", x => x.Id);
                table.CheckConstraint("CK_RequestDay_Parent", "num_nonnulls(\"LeaveRequestId\", \"WfhRequestId\") = 1 AND \"Days\" >= 0");
                table.ForeignKey(
                    name: "FK_RequestDayAllocations_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RequestDayAllocations_Departments_DepartmentId_Organization~",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_RequestDayAllocations_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_RequestDayAllocations_LeaveRequests_LeaveRequestId",
                    column: x => x.LeaveRequestId,
                    principalTable: "LeaveRequests",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_RequestDayAllocations_WfhRequests_WfhRequestId",
                    column: x => x.WfhRequestId,
                    principalTable: "WfhRequests",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "StatutoryLeaveAllocations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LotId = table.Column<Guid>(type: "uuid", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Days = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PayableOnReleaseDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                State = table.Column<string>(type: "text", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StatutoryLeaveAllocations", x => x.Id);
                table.CheckConstraint("CK_StatutoryLeaveAllocations_Days", "\"Days\" > 0 AND \"PayableOnReleaseDays\" >= 0 AND \"PayableOnReleaseDays\" <= \"Days\"");
                table.ForeignKey(
                    name: "FK_StatutoryLeaveAllocations_LeaveRequests_RequestId",
                    column: x => x.RequestId,
                    principalTable: "LeaveRequests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StatutoryLeaveAllocations_StatutoryLeaveLots_LotId",
                    column: x => x.LotId,
                    principalTable: "StatutoryLeaveLots",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LeaveTransactions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LeaveType = table.Column<string>(type: "text", nullable: false),
                Type = table.Column<string>(type: "text", nullable: false),
                Change = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                OrganizationEarnedChange = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                ReferenceId = table.Column<Guid>(type: "uuid", nullable: true),
                Note = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                AttributionDate = table.Column<DateOnly>(type: "date", nullable: true),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LeaveTransactions", x => x.Id);
                table.ForeignKey(
                    name: "FK_LeaveTransactions_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_LeaveTransactions_Departments_DepartmentId_OrganizationId",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_LeaveTransactions_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "NotificationTemplates",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EventType = table.Column<string>(type: "text", nullable: false),
                Channel = table.Column<string>(type: "text", nullable: false),
                SubjectTemplate = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                BodyTemplate = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NotificationTemplates", x => x.Id);
                table.ForeignKey(
                    name: "FK_NotificationTemplates_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "OrganisationTaxDetails",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PanNumber = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                TanNumber = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                TdsCircle = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                TaxPaymentFrequency = table.Column<string>(type: "text", nullable: false),
                DeductorType = table.Column<string>(type: "text", nullable: false),
                AuthorizedPersonName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                AuthorizedPersonFatherName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                AuthorizedPersonDesignation = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrganisationTaxDetails", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OrganizationLeaveEncashmentSnapshots",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PaySlipId = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                BenefitScheduleId = table.Column<Guid>(type: "uuid", nullable: false),
                ExitDate = table.Column<DateOnly>(type: "date", nullable: false),
                Days = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                MonthlyBasic = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PayoutAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                TaxableAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                State = table.Column<string>(type: "text", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrganizationLeaveEncashmentSnapshots", x => x.Id);
                table.ForeignKey(
                    name: "FK_OrganizationLeaveEncashmentSnapshots_EarnedLeaveBenefitSche~",
                    column: x => x.BenefitScheduleId,
                    principalTable: "EarnedLeaveBenefitSchedules",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_OrganizationLeaveEncashmentSnapshots_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Organizations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Timezone = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                AuthorizationRevision = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                LegalName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                RegistrationNumber = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                EmailDomain = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                Type = table.Column<string>(type: "text", nullable: false),
                Singleton = table.Column<bool>(type: "boolean", nullable: false, computedColumnSql: "true", stored: true),
                Status = table.Column<string>(type: "text", nullable: false),
                IndustryType = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                GstNumber = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                PanNumber = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Website = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Organizations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OvertimePolicies",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                CompensationType = table.Column<string>(type: "text", nullable: false),
                PayoutMultiplier = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                MinimumMinutesToQualify = table.Column<int>(type: "integer", nullable: false),
                MaxOvertimeHoursPerMonth = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OvertimePolicies", x => x.Id);
                table.ForeignKey(
                    name: "FK_OvertimePolicies_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_OvertimePolicies_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PayDeductions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Days = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Reason = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                IsRevoked = table.Column<bool>(type: "boolean", nullable: false),
                RevokedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                RevokedById = table.Column<Guid>(type: "uuid", nullable: true),
                RevocationReason = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PayDeductions", x => x.Id);
                table.ForeignKey(
                    name: "FK_PayDeductions_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PayDeductions_Departments_DepartmentId_OrganizationId",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PayDeductions_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PayDeductions_Employees_RevokedById",
                    column: x => x.RevokedById,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PayDeductions_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PayrollAdjustments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AttributionDate = table.Column<DateOnly>(type: "date", nullable: false),
                AdjustmentType = table.Column<int>(type: "integer", nullable: false),
                EarningComponentId = table.Column<Guid>(type: "uuid", nullable: true),
                DeductionComponentId = table.Column<Guid>(type: "uuid", nullable: true),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Reason = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                PayPeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                PayPeriodEnd = table.Column<DateOnly>(type: "date", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PayrollAdjustments", x => x.Id);
                table.ForeignKey(
                    name: "FK_PayrollAdjustments_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PayrollAdjustments_DeductionComponents_DeductionComponentId",
                    column: x => x.DeductionComponentId,
                    principalTable: "DeductionComponents",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_PayrollAdjustments_Departments_DepartmentId_OrganizationId",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PayrollAdjustments_EarningComponents_EarningComponentId",
                    column: x => x.EarningComponentId,
                    principalTable: "EarningComponents",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_PayrollAdjustments_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PayrollAdjustments_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PayrollRuns",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PayScheduleId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                PayrollType = table.Column<int>(type: "integer", nullable: false),
                PayPeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                PayPeriodEnd = table.Column<DateOnly>(type: "date", nullable: false),
                PayDate = table.Column<DateOnly>(type: "date", nullable: false),
                TotalEmployeesProcessed = table.Column<int>(type: "integer", nullable: false),
                TotalGrossPay = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                TotalDeductions = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                TotalNetPay = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PayrollRuns", x => x.Id);
                table.ForeignKey(
                    name: "FK_PayrollRuns_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PayrollRuns_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PaySchedules",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PayScheduleType = table.Column<string>(type: "text", nullable: false),
                PayDay = table.Column<string>(type: "text", nullable: false),
                CustomPayDay = table.Column<int>(type: "integer", nullable: true),
                WorkingDaysCalculationType = table.Column<string>(type: "text", nullable: false),
                FixedWorkingDays = table.Column<int>(type: "integer", nullable: true),
                IncludeHolidays = table.Column<bool>(type: "boolean", nullable: false),
                IncludeWeekends = table.Column<bool>(type: "boolean", nullable: false),
                MidMonthJoinBehavior = table.Column<string>(type: "text", nullable: false),
                DeferralCutoffDay = table.Column<int>(type: "integer", nullable: true),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaySchedules", x => x.Id);
                table.ForeignKey(
                    name: "FK_PaySchedules_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ProfessionalTaxConfigurations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                LocationName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                State = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                StateCode = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                PtNumber = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                IsProfessionalTaxSupported = table.Column<bool>(type: "boolean", nullable: false),
                TaxConfigurationFrequency = table.Column<string>(type: "text", nullable: false),
                GrossSalaryConfigurationFrequency = table.Column<string>(type: "text", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProfessionalTaxConfigurations", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProfessionalTaxConfigurations_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PublicHolidays",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Type = table.Column<string>(type: "text", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PublicHolidays", x => x.Id);
                table.ForeignKey(
                    name: "FK_PublicHolidays_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_PublicHolidays_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PushSubscriptions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                Endpoint = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                P256dh = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Auth = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DeviceName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PushSubscriptions", x => x.Id);
                table.ForeignKey(
                    name: "FK_PushSubscriptions_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PushSubscriptions_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ReimbursementComponents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DisplayName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                ReimbursementType = table.Column<string>(type: "text", nullable: false),
                MaxLimit = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                CarryForwardOption = table.Column<string>(type: "text", nullable: false),
                IsIncludedInCtc = table.Column<bool>(type: "boolean", nullable: false),
                IsIncludedInSalaryStructure = table.Column<bool>(type: "boolean", nullable: false),
                IsFbpComponent = table.Column<bool>(type: "boolean", nullable: false),
                IsOptIn = table.Column<bool>(type: "boolean", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReimbursementComponents", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReimbursementComponents_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ResignationPolicies",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RequiredNoticeDays = table.Column<int>(type: "integer", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResignationPolicies", x => x.Id);
                table.CheckConstraint("CK_ResignationPolicy_Notice", "\"RequiredNoticeDays\" >= 0 AND \"RequiredNoticeDays\" <= 3650");
                table.ForeignKey(
                    name: "FK_ResignationPolicies_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ResignationPolicies_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ResignationRequests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                NoticeDate = table.Column<DateOnly>(type: "date", nullable: false),
                RequestedLastWorkingDay = table.Column<DateOnly>(type: "date", nullable: false),
                ApprovedLastWorkingDay = table.Column<DateOnly>(type: "date", nullable: true),
                NoticePeriodDaysRequired = table.Column<int>(type: "integer", nullable: false),
                NoticePeriodDaysServed = table.Column<int>(type: "integer", nullable: false),
                WaiveNoticeShortfall = table.Column<bool>(type: "boolean", nullable: false),
                Reason = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                EmployeeComments = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                Status = table.Column<string>(type: "text", nullable: false),
                WithdrawnAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                WithdrawalReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                WithdrawalRequestedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                WithdrawalReviewedById = table.Column<Guid>(type: "uuid", nullable: true),
                WithdrawalReviewedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                WithdrawalRejectedReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                EmployeeSeparationId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                ApprovedById = table.Column<Guid>(type: "uuid", nullable: true),
                ApprovedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                RejectedById = table.Column<Guid>(type: "uuid", nullable: true),
                RejectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                RejectedReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResignationRequests", x => x.Id);
                table.CheckConstraint("CK_Resignation_Dates", "\"RequestedLastWorkingDay\" >= \"NoticeDate\" AND (\"ApprovedLastWorkingDay\" IS NULL OR \"ApprovedLastWorkingDay\" >= \"NoticeDate\")");
                table.CheckConstraint("CK_Resignation_Notice", "\"NoticePeriodDaysRequired\" >= 0 AND \"NoticePeriodDaysServed\" >= 0");
                table.ForeignKey(
                    name: "FK_ResignationRequests_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ResignationRequests_Departments_DepartmentId_OrganizationId",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ResignationRequests_EmployeeSeparations_EmployeeSeparationId",
                    column: x => x.EmployeeSeparationId,
                    principalTable: "EmployeeSeparations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ResignationRequests_Employees_ApprovedById",
                    column: x => x.ApprovedById,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ResignationRequests_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ResignationRequests_Employees_RejectedById",
                    column: x => x.RejectedById,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ResignationRequests_Employees_WithdrawalReviewedById",
                    column: x => x.WithdrawalReviewedById,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ResignationRequests_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Roles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                IsScopedAssignable = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Roles", x => x.Id);
                table.UniqueConstraint("AK_Roles_Id_OrganizationId", x => new { x.Id, x.OrganizationId });
                table.ForeignKey(
                    name: "FK_Roles_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Salaries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PreviousSalaryId = table.Column<Guid>(type: "uuid", nullable: true),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                AnnualCtc = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Salaries", x => x.Id);
                table.ForeignKey(
                    name: "FK_Salaries_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Salaries_Departments_DepartmentId_OrganizationId",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Salaries_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Salaries_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Salaries_Salaries_PreviousSalaryId",
                    column: x => x.PreviousSalaryId,
                    principalTable: "Salaries",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "SalaryRevisions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                PayoutMonth = table.Column<DateOnly>(type: "date", nullable: false),
                PreviousCtc = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                RevisedCtc = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                RevisionStatus = table.Column<string>(type: "text", nullable: false),
                NewSalaryCalculationType = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OldSalaryCalculationType = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                ChangeInPercentage = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Components = table.Column<string>(type: "jsonb", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SalaryRevisions", x => x.Id);
                table.ForeignKey(
                    name: "FK_SalaryRevisions_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SalaryRevisions_Departments_DepartmentId_OrganizationId",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SalaryRevisions_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SalaryRevisions_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Shifts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                WorkingPeriods = table.Column<string>(type: "jsonb", nullable: false),
                ExpectedMinutes = table.Column<int>(type: "integer", nullable: true),
                CheckoutGraceMinutes = table.Column<int>(type: "integer", nullable: false),
                MaximumOpenMinutes = table.Column<int>(type: "integer", nullable: false),
                ScheduleVersions = table.Column<string>(type: "jsonb", nullable: false),
                GracePeriodMinutes = table.Column<int>(type: "integer", nullable: false),
                IsFlexibleHours = table.Column<bool>(type: "boolean", nullable: false),
                IsRemoteAllowed = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Shifts", x => x.Id);
                table.ForeignKey(
                    name: "FK_Shifts_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_Shifts_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TimeSheets",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                HoursWorked = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                HoursObserved = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                Status = table.Column<string>(type: "text", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TimeSheets", x => x.Id);
                table.ForeignKey(
                    name: "FK_TimeSheets_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TimeSheets_Departments_DepartmentId_OrganizationId",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TimeSheets_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TimeSheets_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AuthorizationRevision = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                ClerkId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                FirstName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                LastName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.Id);
                table.ForeignKey(
                    name: "FK_Users_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "WfhPolicies",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                Period = table.Column<string>(type: "text", nullable: false),
                ResetMonth = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                AllottedDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                AllowHalfDay = table.Column<bool>(type: "boolean", nullable: false),
                MinimumNoticeDays = table.Column<int>(type: "integer", nullable: false),
                AllowConsecutiveDaysLimit = table.Column<int>(type: "integer", nullable: true),
                RequireManagerApproval = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WfhPolicies", x => x.Id);
                table.CheckConstraint("CK_WfhPolicies_ResetMonth", "\"ResetMonth\" BETWEEN 1 AND 12");
                table.ForeignKey(
                    name: "FK_WfhPolicies_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WfhPolicies_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "WorkWeekProfiles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId1 = table.Column<Guid>(type: "uuid", nullable: true),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Description = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Monday = table.Column<int[]>(type: "integer[]", nullable: false),
                Tuesday = table.Column<int[]>(type: "integer[]", nullable: false),
                Wednesday = table.Column<int[]>(type: "integer[]", nullable: false),
                Thursday = table.Column<int[]>(type: "integer[]", nullable: false),
                Friday = table.Column<int[]>(type: "integer[]", nullable: false),
                Saturday = table.Column<int[]>(type: "integer[]", nullable: false),
                Sunday = table.Column<int[]>(type: "integer[]", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WorkWeekProfiles", x => x.Id);
                table.ForeignKey(
                    name: "FK_WorkWeekProfiles_Branches_BranchId1",
                    column: x => x.BranchId1,
                    principalTable: "Branches",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_WorkWeekProfiles_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ProfessionalTaxSlabs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ProfessionalTaxConfigurationId = table.Column<Guid>(type: "uuid", nullable: false),
                StartAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                EndAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PayAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                IsFemaleExempted = table.Column<bool>(type: "boolean", nullable: false),
                DeductionMonths = table.Column<string[]>(type: "text[]", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProfessionalTaxSlabs", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProfessionalTaxSlabs_ProfessionalTaxConfigurations_Professi~",
                    column: x => x.ProfessionalTaxConfigurationId,
                    principalTable: "ProfessionalTaxConfigurations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ReimbursementBalances",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                ReimbursementComponentId = table.Column<Guid>(type: "uuid", nullable: false),
                TotalAllotted = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                ClaimedSoFar = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PendingAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                FiscalPeriod_EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                FiscalPeriod_StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReimbursementBalances", x => x.Id);
                table.UniqueConstraint("AK_ReimbursementBalances_Id_OrganizationId", x => new { x.Id, x.OrganizationId });
                table.CheckConstraint("CK_ReimbursementBalance_PendingAmount", "\"PendingAmount\" >= 0");
                table.ForeignKey(
                    name: "FK_ReimbursementBalances_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ReimbursementBalances_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ReimbursementBalances_ReimbursementComponents_Reimbursement~",
                    column: x => x.ReimbursementComponentId,
                    principalTable: "ReimbursementComponents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "RolePermissions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                PermissionName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RolePermissions", x => x.Id);
                table.ForeignKey(
                    name: "FK_RolePermissions_Roles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "Roles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PaySlips",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PayrollRunId = table.Column<Guid>(type: "uuid", nullable: true),
                EmployeeSeparationId = table.Column<Guid>(type: "uuid", nullable: true),
                SalaryId = table.Column<Guid>(type: "uuid", nullable: false),
                BankDetailId = table.Column<Guid>(type: "uuid", nullable: true),
                PayPeriodStart = table.Column<DateOnly>(type: "date", nullable: false),
                PayPeriodEnd = table.Column<DateOnly>(type: "date", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                TotalLopDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                AppliedDivisor = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                GrossPay = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                TotalDeductions = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                NetPay = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaySlips", x => x.Id);
                table.ForeignKey(
                    name: "FK_PaySlips_BankDetails_BankDetailId",
                    column: x => x.BankDetailId,
                    principalTable: "BankDetails",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_PaySlips_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PaySlips_Departments_DepartmentId_OrganizationId",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PaySlips_EmployeeSeparations_EmployeeSeparationId",
                    column: x => x.EmployeeSeparationId,
                    principalTable: "EmployeeSeparations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PaySlips_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PaySlips_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PaySlips_PayrollRuns_PayrollRunId",
                    column: x => x.PayrollRunId,
                    principalTable: "PayrollRuns",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_PaySlips_Salaries_SalaryId",
                    column: x => x.SalaryId,
                    principalTable: "Salaries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SalaryDeductions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SalaryId = table.Column<Guid>(type: "uuid", nullable: false),
                DeductionComponentId = table.Column<Guid>(type: "uuid", nullable: false),
                Value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SalaryDeductions", x => x.Id);
                table.ForeignKey(
                    name: "FK_SalaryDeductions_DeductionComponents_DeductionComponentId",
                    column: x => x.DeductionComponentId,
                    principalTable: "DeductionComponents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SalaryDeductions_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SalaryDeductions_Salaries_SalaryId",
                    column: x => x.SalaryId,
                    principalTable: "Salaries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SalaryEarnings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SalaryId = table.Column<Guid>(type: "uuid", nullable: false),
                EarningComponentId = table.Column<Guid>(type: "uuid", nullable: false),
                CalculationType = table.Column<string>(type: "text", nullable: false),
                Value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SalaryEarnings", x => x.Id);
                table.ForeignKey(
                    name: "FK_SalaryEarnings_EarningComponents_EarningComponentId",
                    column: x => x.EarningComponentId,
                    principalTable: "EarningComponents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SalaryEarnings_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_SalaryEarnings_Salaries_SalaryId",
                    column: x => x.SalaryId,
                    principalTable: "Salaries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ProfileImages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Type = table.Column<string>(type: "text", nullable: false),
                ObjectKey = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                ContactId = table.Column<Guid>(type: "uuid", nullable: true),
                DesignationId = table.Column<Guid>(type: "uuid", nullable: true),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProfileImages", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProfileImages_Departments_DepartmentId",
                    column: x => x.DepartmentId,
                    principalTable: "Departments",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_ProfileImages_Designations_DesignationId",
                    column: x => x.DesignationId,
                    principalTable: "Designations",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_ProfileImages_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_ProfileImages_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_ProfileImages_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "UserRoles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                DirectReportsOnly = table.Column<bool>(type: "boolean", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserRoles", x => x.Id);
                table.CheckConstraint("CK_UserRole_Scope", "(\"DepartmentId\" IS NULL OR \"BranchId\" IS NOT NULL) AND (NOT \"DirectReportsOnly\" OR (\"BranchId\" IS NULL AND \"DepartmentId\" IS NULL))");
                table.ForeignKey(
                    name: "FK_UserRoles_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_UserRoles_Departments_DepartmentId_BranchId_OrganizationId",
                    columns: x => new { x.DepartmentId, x.BranchId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "BranchId", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_UserRoles_Roles_RoleId_OrganizationId",
                    columns: x => new { x.RoleId, x.OrganizationId },
                    principalTable: "Roles",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_UserRoles_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ReimbursementClaims",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ReimbursementComponentId = table.Column<Guid>(type: "uuid", nullable: false),
                ClaimNumber = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                ClaimDate = table.Column<DateOnly>(type: "date", nullable: false),
                ClaimedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                ApprovedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                ReservationBalanceId = table.Column<Guid>(type: "uuid", nullable: true),
                ReservedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                Description = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                ProofFileId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                ApprovedById = table.Column<Guid>(type: "uuid", nullable: true),
                ApprovedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                RejectedById = table.Column<Guid>(type: "uuid", nullable: true),
                RejectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                RejectedReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReimbursementClaims", x => x.Id);
                table.CheckConstraint("CK_ReimbursementClaim_Reservation", "\"ReservedAmount\" >= 0 AND (\"ReservedAmount\" = 0 OR \"ReservationBalanceId\" IS NOT NULL)");
                table.ForeignKey(
                    name: "FK_ReimbursementClaims_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReimbursementClaims_Departments_DepartmentId_OrganizationId",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReimbursementClaims_Employees_ApprovedById",
                    column: x => x.ApprovedById,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReimbursementClaims_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReimbursementClaims_Employees_RejectedById",
                    column: x => x.RejectedById,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReimbursementClaims_Files_ProofFileId",
                    column: x => x.ProofFileId,
                    principalTable: "Files",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_ReimbursementClaims_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ReimbursementClaims_ReimbursementBalances_ReservationBalanc~",
                    columns: x => new { x.ReservationBalanceId, x.OrganizationId },
                    principalTable: "ReimbursementBalances",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReimbursementClaims_ReimbursementComponents_ReimbursementCo~",
                    column: x => x.ReimbursementComponentId,
                    principalTable: "ReimbursementComponents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PaySlipLineItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AttributionBranchId = table.Column<Guid>(type: "uuid", nullable: true),
                AttributionDate = table.Column<DateOnly>(type: "date", nullable: true),
                SalaryRevisionId = table.Column<Guid>(type: "uuid", nullable: true),
                PaySlipId = table.Column<Guid>(type: "uuid", nullable: false),
                ReferenceComponentId = table.Column<Guid>(type: "uuid", nullable: true),
                ComponentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                ComponentType = table.Column<int>(type: "integer", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                IsArrears = table.Column<bool>(type: "boolean", nullable: false),
                YtdAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaySlipLineItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_PaySlipLineItems_Organizations_OrganizationId",
                    column: x => x.OrganizationId,
                    principalTable: "Organizations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PaySlipLineItems_PaySlips_PaySlipId",
                    column: x => x.PaySlipId,
                    principalTable: "PaySlips",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "StatutoryLeaveCashouts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                CoverageId = table.Column<Guid>(type: "uuid", nullable: false),
                SourceRegime = table.Column<string>(type: "text", nullable: true),
                PaySlipId = table.Column<Guid>(type: "uuid", nullable: true),
                ApprovedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                State = table.Column<string>(type: "text", nullable: false),
                AsOf = table.Column<DateOnly>(type: "date", nullable: false),
                Days = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                UnpostedSeparationDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                DailyWage = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                PayoutAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                TaxableAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                WageEvidence = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                ReviewReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StatutoryLeaveCashouts", x => x.Id);
                table.ForeignKey(
                    name: "FK_StatutoryLeaveCashouts_Branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "Branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StatutoryLeaveCashouts_EarnedLeaveCoverages_CoverageId",
                    column: x => x.CoverageId,
                    principalTable: "EarnedLeaveCoverages",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StatutoryLeaveCashouts_Employees_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "Employees",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StatutoryLeaveCashouts_PaySlips_PaySlipId",
                    column: x => x.PaySlipId,
                    principalTable: "PaySlips",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PayslipBranchAllocations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PaySlipId = table.Column<Guid>(type: "uuid", nullable: false),
                PaySlipLineItemId = table.Column<Guid>(type: "uuid", nullable: false),
                SegmentStart = table.Column<DateOnly>(type: "date", nullable: false),
                SegmentEnd = table.Column<DateOnly>(type: "date", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                DepartmentName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                DepartmentId = table.Column<Guid>(type: "uuid", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PayslipBranchAllocations", x => x.Id);
                table.ForeignKey(
                    name: "FK_PayslipBranchAllocations_Branches_BranchId_OrganizationId",
                    columns: x => new { x.BranchId, x.OrganizationId },
                    principalTable: "Branches",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PayslipBranchAllocations_Departments_DepartmentId_Organizat~",
                    columns: x => new { x.DepartmentId, x.OrganizationId },
                    principalTable: "Departments",
                    principalColumns: new[] { "Id", "OrganizationId" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PayslipBranchAllocations_PaySlipLineItems_PaySlipLineItemId",
                    column: x => x.PaySlipLineItemId,
                    principalTable: "PaySlipLineItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_PayslipBranchAllocations_PaySlips_PaySlipId",
                    column: x => x.PaySlipId,
                    principalTable: "PaySlips",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "StatutoryLeaveCashoutAllocations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CashoutId = table.Column<Guid>(type: "uuid", nullable: false),
                LotId = table.Column<Guid>(type: "uuid", nullable: false),
                UsableDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                ExcessPayableDays = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StatutoryLeaveCashoutAllocations", x => x.Id);
                table.ForeignKey(
                    name: "FK_StatutoryLeaveCashoutAllocations_StatutoryLeaveCashouts_Cas~",
                    column: x => x.CashoutId,
                    principalTable: "StatutoryLeaveCashouts",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_StatutoryLeaveCashoutAllocations_StatutoryLeaveLots_LotId",
                    column: x => x.LotId,
                    principalTable: "StatutoryLeaveLots",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Addresses_BranchId",
            table: "Addresses",
            column: "BranchId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Addresses_EmployeeId",
            table: "Addresses",
            column: "EmployeeId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Addresses_OrganizationId",
            table: "Addresses",
            column: "OrganizationId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AgentSessions_EmployeeId",
            table: "AgentSessions",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_AgentSessions_OrganizationId_EmployeeId",
            table: "AgentSessions",
            columns: new[] { "OrganizationId", "EmployeeId" });

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementAudienceGroups_AnnouncementId",
            table: "AnnouncementAudienceGroups",
            column: "AnnouncementId");

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementAudienceGroups_OrganizationId_AnnouncementId_Po~",
            table: "AnnouncementAudienceGroups",
            columns: new[] { "OrganizationId", "AnnouncementId", "Position" });

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementBranchTargets_AnnouncementId",
            table: "AnnouncementBranchTargets",
            column: "AnnouncementId");

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementBranchTargets_AudienceGroupId_AnnouncementId_Or~",
            table: "AnnouncementBranchTargets",
            columns: new[] { "AudienceGroupId", "AnnouncementId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementBranchTargets_BranchId",
            table: "AnnouncementBranchTargets",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementBranchTargets_OrganizationId_AudienceGroupId_Br~",
            table: "AnnouncementBranchTargets",
            columns: new[] { "OrganizationId", "AudienceGroupId", "BranchId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementDepartmentTargets_AnnouncementId",
            table: "AnnouncementDepartmentTargets",
            column: "AnnouncementId");

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementDepartmentTargets_AudienceGroupId_AnnouncementI~",
            table: "AnnouncementDepartmentTargets",
            columns: new[] { "AudienceGroupId", "AnnouncementId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementDepartmentTargets_DepartmentId",
            table: "AnnouncementDepartmentTargets",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementDepartmentTargets_OrganizationId_AudienceGroupI~",
            table: "AnnouncementDepartmentTargets",
            columns: new[] { "OrganizationId", "AudienceGroupId", "DepartmentId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementDesignationTargets_AnnouncementId",
            table: "AnnouncementDesignationTargets",
            column: "AnnouncementId");

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementDesignationTargets_AudienceGroupId_Announcement~",
            table: "AnnouncementDesignationTargets",
            columns: new[] { "AudienceGroupId", "AnnouncementId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementDesignationTargets_DesignationId",
            table: "AnnouncementDesignationTargets",
            column: "DesignationId");

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementDesignationTargets_OrganizationId_AudienceGroup~",
            table: "AnnouncementDesignationTargets",
            columns: new[] { "OrganizationId", "AudienceGroupId", "DesignationId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementReceipts_AnnouncementId",
            table: "AnnouncementReceipts",
            column: "AnnouncementId");

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementReceipts_EmployeeId",
            table: "AnnouncementReceipts",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_AnnouncementReceipts_OrganizationId_AnnouncementId_Employee~",
            table: "AnnouncementReceipts",
            columns: new[] { "OrganizationId", "AnnouncementId", "EmployeeId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Announcements_AuthorEmployeeId",
            table: "Announcements",
            column: "AuthorEmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_Announcements_OrganizationId_Status_PublishedAt",
            table: "Announcements",
            columns: new[] { "OrganizationId", "Status", "PublishedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Announcements_Status_ScheduledFor",
            table: "Announcements",
            columns: new[] { "Status", "ScheduledFor" },
            filter: "\"DeletedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalConfigurations_BranchId",
            table: "ApprovalConfigurations",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalConfigurations_DepartmentId",
            table: "ApprovalConfigurations",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalConfigurations_EmployeeId",
            table: "ApprovalConfigurations",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalConfigurations_OrganizationId_RequestType_EmployeeI~",
            table: "ApprovalConfigurations",
            columns: new[] { "OrganizationId", "RequestType", "EmployeeId", "DepartmentId", "BranchId" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL")
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalRounds_BranchId_OrganizationId",
            table: "ApprovalRounds",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalRounds_DepartmentId_OrganizationId",
            table: "ApprovalRounds",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalRounds_EmployeeId",
            table: "ApprovalRounds",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalRounds_LeaveRequestId",
            table: "ApprovalRounds",
            column: "LeaveRequestId");

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalRounds_OrganizationId_BranchId",
            table: "ApprovalRounds",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalRounds_OrganizationId_DepartmentId",
            table: "ApprovalRounds",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalRounds_OrganizationId_RequestType_TargetRequestId",
            table: "ApprovalRounds",
            columns: new[] { "OrganizationId", "RequestType", "TargetRequestId" },
            unique: true,
            filter: "\"IsCurrent\"");

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalRounds_OrganizationId_RequestType_TargetRequestId_N~",
            table: "ApprovalRounds",
            columns: new[] { "OrganizationId", "RequestType", "TargetRequestId", "Number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalRounds_RegularizationRequestId",
            table: "ApprovalRounds",
            column: "RegularizationRequestId");

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalRounds_ReimbursementClaimId",
            table: "ApprovalRounds",
            column: "ReimbursementClaimId");

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalRounds_ResignationRequestId",
            table: "ApprovalRounds",
            column: "ResignationRequestId");

        migrationBuilder.CreateIndex(
            name: "IX_ApprovalRounds_WfhRequestId",
            table: "ApprovalRounds",
            column: "WfhRequestId");

        migrationBuilder.CreateIndex(
            name: "IX_AttendancePolicies_BranchId",
            table: "AttendancePolicies",
            column: "BranchId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AttendancePolicies_OrganizationId",
            table: "AttendancePolicies",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_AttendancePolicies_OrganizationId_BranchId",
            table: "AttendancePolicies",
            columns: new[] { "OrganizationId", "BranchId" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL")
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceRegularizationRequests_ApprovedById",
            table: "AttendanceRegularizationRequests",
            column: "ApprovedById");

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceRegularizationRequests_BranchId_OrganizationId",
            table: "AttendanceRegularizationRequests",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceRegularizationRequests_DepartmentId_OrganizationId",
            table: "AttendanceRegularizationRequests",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceRegularizationRequests_EmployeeId",
            table: "AttendanceRegularizationRequests",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceRegularizationRequests_OrganizationId_BranchId",
            table: "AttendanceRegularizationRequests",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceRegularizationRequests_OrganizationId_DepartmentId",
            table: "AttendanceRegularizationRequests",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceRegularizationRequests_OrganizationId_EmployeeId_~",
            table: "AttendanceRegularizationRequests",
            columns: new[] { "OrganizationId", "EmployeeId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceRegularizationRequests_OrganizationId_Status",
            table: "AttendanceRegularizationRequests",
            columns: new[] { "OrganizationId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceRegularizationRequests_RejectedById",
            table: "AttendanceRegularizationRequests",
            column: "RejectedById");

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceRegularizationRequests_ResultingSessionId_Organiz~",
            table: "AttendanceRegularizationRequests",
            columns: new[] { "ResultingSessionId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceRegularizationRequests_SessionId",
            table: "AttendanceRegularizationRequests",
            column: "SessionId");

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceSessions_BranchId_OrganizationId",
            table: "AttendanceSessions",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceSessions_DepartmentId_OrganizationId",
            table: "AttendanceSessions",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceSessions_EmployeeId",
            table: "AttendanceSessions",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceSessions_OrganizationId_BranchId",
            table: "AttendanceSessions",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceSessions_OrganizationId_DepartmentId",
            table: "AttendanceSessions",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceSessions_OrganizationId_EmployeeId_CheckIn",
            table: "AttendanceSessions",
            columns: new[] { "OrganizationId", "EmployeeId", "CheckIn" });

        migrationBuilder.CreateIndex(
            name: "IX_AttendanceSessions_OrganizationId_EmployeeId_Date",
            table: "AttendanceSessions",
            columns: new[] { "OrganizationId", "EmployeeId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_EmployeeId",
            table: "AuditLogs",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_OrganizationId",
            table: "AuditLogs",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_UserId",
            table: "AuditLogs",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_BankDetails_EmployeeId",
            table: "BankDetails",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_BankDetails_OrganizationId",
            table: "BankDetails",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_BenefitComponents_OrganizationId_BenefitName",
            table: "BenefitComponents",
            columns: new[] { "OrganizationId", "BenefitName" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BranchCronExecutions_BranchId",
            table: "BranchCronExecutions",
            column: "BranchId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_BranchCronExecutions_OrganizationId",
            table: "BranchCronExecutions",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_BranchDocumentRequirements_BranchId",
            table: "BranchDocumentRequirements",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_BranchDocumentRequirements_OrganizationId_BranchId_Name",
            table: "BranchDocumentRequirements",
            columns: new[] { "OrganizationId", "BranchId", "Name" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL")
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_BranchEmployeeCodeSequences_OrganizationId_BranchId",
            table: "BranchEmployeeCodeSequences",
            columns: new[] { "OrganizationId", "BranchId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Branches_OrganizationId",
            table: "Branches",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_Branches_OrganizationId_Code",
            table: "Branches",
            columns: new[] { "OrganizationId", "Code" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Branches_WorkWeekProfileId",
            table: "Branches",
            column: "WorkWeekProfileId");

        migrationBuilder.CreateIndex(
            name: "IX_CandidateDocuments_CandidateOnboardingId",
            table: "CandidateDocuments",
            column: "CandidateOnboardingId");

        migrationBuilder.CreateIndex(
            name: "IX_CandidateDocuments_FileId",
            table: "CandidateDocuments",
            column: "FileId");

        migrationBuilder.CreateIndex(
            name: "IX_CandidateDocuments_OrganizationId_CandidateOnboardingId_Req~",
            table: "CandidateDocuments",
            columns: new[] { "OrganizationId", "CandidateOnboardingId", "RequirementId" },
            unique: true,
            filter: "\"IsCurrent\" = TRUE AND \"DeletedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_CandidateDocuments_RequirementId",
            table: "CandidateDocuments",
            column: "RequirementId");

        migrationBuilder.CreateIndex(
            name: "IX_CandidateDocuments_VerifiedById",
            table: "CandidateDocuments",
            column: "VerifiedById");

        migrationBuilder.CreateIndex(
            name: "IX_CandidateOnboardings_BranchId",
            table: "CandidateOnboardings",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_CandidateOnboardings_ConvertedEmployeeId",
            table: "CandidateOnboardings",
            column: "ConvertedEmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_CandidateOnboardings_CreatedById",
            table: "CandidateOnboardings",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_CandidateOnboardings_DepartmentId",
            table: "CandidateOnboardings",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_CandidateOnboardings_DesignationId",
            table: "CandidateOnboardings",
            column: "DesignationId");

        migrationBuilder.CreateIndex(
            name: "IX_CandidateOnboardings_InvitationId",
            table: "CandidateOnboardings",
            column: "InvitationId",
            unique: true,
            filter: "\"InvitationId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_CandidateOnboardings_JoiningTemplateId",
            table: "CandidateOnboardings",
            column: "JoiningTemplateId");

        migrationBuilder.CreateIndex(
            name: "IX_CandidateOnboardings_MagicTokenHash",
            table: "CandidateOnboardings",
            column: "MagicTokenHash",
            unique: true,
            filter: "\"MagicTokenHash\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_CandidateOnboardings_OfferTemplateId",
            table: "CandidateOnboardings",
            column: "OfferTemplateId");

        migrationBuilder.CreateIndex(
            name: "IX_CandidateOnboardings_OrganizationId_BranchId_Status",
            table: "CandidateOnboardings",
            columns: new[] { "OrganizationId", "BranchId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_CandidateOnboardings_ShiftId",
            table: "CandidateOnboardings",
            column: "ShiftId");

        migrationBuilder.CreateIndex(
            name: "IX_CandidateOnboardings_WorkWeekProfileId",
            table: "CandidateOnboardings",
            column: "WorkWeekProfileId");

        migrationBuilder.CreateIndex(
            name: "IX_CandidatePortalActivities_CandidateOnboardingId",
            table: "CandidatePortalActivities",
            column: "CandidateOnboardingId");

        migrationBuilder.CreateIndex(
            name: "IX_CandidatePortalActivities_OrganizationId_CandidateOnboardin~",
            table: "CandidatePortalActivities",
            columns: new[] { "OrganizationId", "CandidateOnboardingId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Contacts_EmployeeId",
            table: "Contacts",
            column: "EmployeeId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Contacts_OrganizationId",
            table: "Contacts",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_Contacts_TargetOrganizationId",
            table: "Contacts",
            column: "TargetOrganizationId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Contacts_UserId",
            table: "Contacts",
            column: "UserId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DailyProductivityLogs_BranchId_OrganizationId",
            table: "DailyProductivityLogs",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_DailyProductivityLogs_DepartmentId_OrganizationId",
            table: "DailyProductivityLogs",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_DailyProductivityLogs_EmployeeId",
            table: "DailyProductivityLogs",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_DailyProductivityLogs_OrganizationId_BranchId",
            table: "DailyProductivityLogs",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_DailyProductivityLogs_OrganizationId_DepartmentId",
            table: "DailyProductivityLogs",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_DailyProductivityLogs_OrganizationId_EmployeeId_Date",
            table: "DailyProductivityLogs",
            columns: new[] { "OrganizationId", "EmployeeId", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DeductionComponents_OrganizationId_DeductionName",
            table: "DeductionComponents",
            columns: new[] { "OrganizationId", "DeductionName" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Departments_BranchId",
            table: "Departments",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_Departments_OrganizationId",
            table: "Departments",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_Departments_OrganizationId_BranchId_Name",
            table: "Departments",
            columns: new[] { "OrganizationId", "BranchId", "Name" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Designations_DepartmentId",
            table: "Designations",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_Designations_OrganizationId",
            table: "Designations",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_Designations_OrganizationId_DepartmentId_ParentDesignationI~",
            table: "Designations",
            columns: new[] { "OrganizationId", "DepartmentId", "ParentDesignationId", "Title" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL")
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_Designations_ParentDesignationId",
            table: "Designations",
            column: "ParentDesignationId");

        migrationBuilder.CreateIndex(
            name: "IX_EarnedLeaveBenefitCheckpoints_EmployeeId",
            table: "EarnedLeaveBenefitCheckpoints",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_EarnedLeaveBenefitCheckpoints_OrganizationId_EmployeeId",
            table: "EarnedLeaveBenefitCheckpoints",
            columns: new[] { "OrganizationId", "EmployeeId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EarnedLeaveBenefitSchedules_BranchId",
            table: "EarnedLeaveBenefitSchedules",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_EarnedLeaveBenefitSchedules_OrganizationId_BranchId_Effecti~",
            table: "EarnedLeaveBenefitSchedules",
            columns: new[] { "OrganizationId", "BranchId", "EffectiveFrom" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_EarnedLeaveCoverages_BranchId",
            table: "EarnedLeaveCoverages",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_EarnedLeaveCoverages_DesignationId",
            table: "EarnedLeaveCoverages",
            column: "DesignationId");

        migrationBuilder.CreateIndex(
            name: "IX_EarnedLeaveCoverages_EmployeeId",
            table: "EarnedLeaveCoverages",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_EarnedLeaveCoverages_OrganizationId_BranchId_EmployeeId_Des~",
            table: "EarnedLeaveCoverages",
            columns: new[] { "OrganizationId", "BranchId", "EmployeeId", "DesignationId", "EffectiveFrom" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_EarnedLeaveDayFacts_BranchId",
            table: "EarnedLeaveDayFacts",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_EarnedLeaveDayFacts_EmployeeId",
            table: "EarnedLeaveDayFacts",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_EarnedLeaveDayFacts_OrganizationId_EmployeeId_Date_Revision",
            table: "EarnedLeaveDayFacts",
            columns: new[] { "OrganizationId", "EmployeeId", "Date", "Revision" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EarningComponents_OrganizationId_DisplayName",
            table: "EarningComponents",
            columns: new[] { "OrganizationId", "DisplayName" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeAssignments_BranchId_OrganizationId",
            table: "EmployeeAssignments",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeAssignments_DepartmentId",
            table: "EmployeeAssignments",
            column: "DepartmentId");

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeAssignments_DesignationId",
            table: "EmployeeAssignments",
            column: "DesignationId");

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeAssignments_EmployeeId_OrganizationId",
            table: "EmployeeAssignments",
            columns: new[] { "EmployeeId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeAssignments_OrganizationId_BranchId_EffectiveFrom",
            table: "EmployeeAssignments",
            columns: new[] { "OrganizationId", "BranchId", "EffectiveFrom" });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeAssignments_OrganizationId_EmployeeId_EffectiveFrom",
            table: "EmployeeAssignments",
            columns: new[] { "OrganizationId", "EmployeeId", "EffectiveFrom" });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeAssignments_ShiftId",
            table: "EmployeeAssignments",
            column: "ShiftId");

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeAssignments_WorkWeekProfileId",
            table: "EmployeeAssignments",
            column: "WorkWeekProfileId");

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeFbpDeclarations_BranchId_OrganizationId",
            table: "EmployeeFbpDeclarations",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeFbpDeclarations_DepartmentId_OrganizationId",
            table: "EmployeeFbpDeclarations",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeFbpDeclarations_EmployeeId",
            table: "EmployeeFbpDeclarations",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeFbpDeclarations_OrganizationId_BranchId",
            table: "EmployeeFbpDeclarations",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeFbpDeclarations_OrganizationId_DepartmentId",
            table: "EmployeeFbpDeclarations",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_Employees_OrganizationId",
            table: "Employees",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_Employees_OrganizationId_EmployeeCode",
            table: "Employees",
            columns: new[] { "OrganizationId", "EmployeeCode" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL AND \"EmployeeCode\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Employees_UserId",
            table: "Employees",
            column: "UserId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeSeparations_BranchId_OrganizationId",
            table: "EmployeeSeparations",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeSeparations_DepartmentId_OrganizationId",
            table: "EmployeeSeparations",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeSeparations_EmployeeId",
            table: "EmployeeSeparations",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeSeparations_OrganizationId_BranchId",
            table: "EmployeeSeparations",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeSeparations_OrganizationId_DepartmentId",
            table: "EmployeeSeparations",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeSeparations_OrganizationId_EmployeeId",
            table: "EmployeeSeparations",
            columns: new[] { "OrganizationId", "EmployeeId" });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeSeparations_UpdatedById",
            table: "EmployeeSeparations",
            column: "UpdatedById");

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeSupervisors_EmployeeId_OrganizationId",
            table: "EmployeeSupervisors",
            columns: new[] { "EmployeeId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeSupervisors_OrganizationId_EmployeeId_SupervisorId",
            table: "EmployeeSupervisors",
            columns: new[] { "OrganizationId", "EmployeeId", "SupervisorId" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeSupervisors_OrganizationId_SupervisorId",
            table: "EmployeeSupervisors",
            columns: new[] { "OrganizationId", "SupervisorId" });

        migrationBuilder.CreateIndex(
            name: "IX_EmployeeSupervisors_SupervisorId_OrganizationId",
            table: "EmployeeSupervisors",
            columns: new[] { "SupervisorId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_EpfConfigurations_OrganizationId",
            table: "EpfConfigurations",
            column: "OrganizationId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EsiConfigurations_OrganizationId",
            table: "EsiConfigurations",
            column: "OrganizationId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Files_BranchId_OrganizationId",
            table: "Files",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_Files_EmployeeId",
            table: "Files",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_Files_OrganizationId_EmployeeId_Purpose",
            table: "Files",
            columns: new[] { "OrganizationId", "EmployeeId", "Purpose" });

        migrationBuilder.CreateIndex(
            name: "IX_Files_OrganizationId_EmployeeId_RequirementId",
            table: "Files",
            columns: new[] { "OrganizationId", "EmployeeId", "RequirementId" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL AND \"RequirementId\" IS NOT NULL AND \"EmployeeId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Files_OrganizationId_VerificationStatus",
            table: "Files",
            columns: new[] { "OrganizationId", "VerificationStatus" });

        migrationBuilder.CreateIndex(
            name: "IX_Files_RequirementId",
            table: "Files",
            column: "RequirementId");

        migrationBuilder.CreateIndex(
            name: "IX_Files_UploadedByCandidateId",
            table: "Files",
            column: "UploadedByCandidateId");

        migrationBuilder.CreateIndex(
            name: "IX_Files_UploadedById",
            table: "Files",
            column: "UploadedById");

        migrationBuilder.CreateIndex(
            name: "IX_Files_VerifiedById",
            table: "Files",
            column: "VerifiedById");

        migrationBuilder.CreateIndex(
            name: "IX_InAppNotifications_ActorEmployeeId_OrganizationId",
            table: "InAppNotifications",
            columns: new[] { "ActorEmployeeId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_InAppNotifications_CreatedAt",
            table: "InAppNotifications",
            column: "CreatedAt");

        migrationBuilder.CreateIndex(
            name: "IX_InAppNotifications_EmployeeId_OrganizationId",
            table: "InAppNotifications",
            columns: new[] { "EmployeeId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_InAppNotifications_OrganizationId_EmployeeId_CreatedAt_Id",
            table: "InAppNotifications",
            columns: new[] { "OrganizationId", "EmployeeId", "CreatedAt", "Id" },
            descending: new[] { false, false, true, true },
            filter: "\"ArchivedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InAppNotifications_OrganizationId_EmployeeId_DeduplicationK~",
            table: "InAppNotifications",
            columns: new[] { "OrganizationId", "EmployeeId", "DeduplicationKey" },
            unique: true,
            filter: "\"DeduplicationKey\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InAppNotifications_OrganizationId_EntityType_EntityId",
            table: "InAppNotifications",
            columns: new[] { "OrganizationId", "EntityType", "EntityId" },
            filter: "\"EntityId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InAppNotifications_Unread",
            table: "InAppNotifications",
            columns: new[] { "OrganizationId", "EmployeeId" },
            filter: "\"ReadAt\" IS NULL AND \"ArchivedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InAppNotifications_Unseen",
            table: "InAppNotifications",
            columns: new[] { "OrganizationId", "EmployeeId" },
            filter: "\"SeenAt\" IS NULL AND \"ArchivedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_InvestmentDeclarationItems_InvestmentDeclarationId",
            table: "InvestmentDeclarationItems",
            column: "InvestmentDeclarationId");

        migrationBuilder.CreateIndex(
            name: "IX_InvestmentDeclarationItems_ProofFileId",
            table: "InvestmentDeclarationItems",
            column: "ProofFileId");

        migrationBuilder.CreateIndex(
            name: "IX_InvestmentDeclarations_BranchId_OrganizationId",
            table: "InvestmentDeclarations",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_InvestmentDeclarations_DepartmentId_OrganizationId",
            table: "InvestmentDeclarations",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_InvestmentDeclarations_EmployeeId",
            table: "InvestmentDeclarations",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_InvestmentDeclarations_OrganizationId_BranchId",
            table: "InvestmentDeclarations",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_InvestmentDeclarations_OrganizationId_DepartmentId",
            table: "InvestmentDeclarations",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_InvestmentDeclarations_ReviewedById",
            table: "InvestmentDeclarations",
            column: "ReviewedById");

        migrationBuilder.CreateIndex(
            name: "IX_InvitationRole_BranchId",
            table: "InvitationRole",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_InvitationRole_DepartmentId_BranchId_OrganizationId",
            table: "InvitationRole",
            columns: new[] { "DepartmentId", "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_InvitationRole_InvitationId_RoleId_BranchId_DepartmentId_Di~",
            table: "InvitationRole",
            columns: new[] { "InvitationId", "RoleId", "BranchId", "DepartmentId", "DirectReportsOnly" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_InvitationRole_RoleId",
            table: "InvitationRole",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_BranchId",
            table: "Invitations",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_DepartmentId_BranchId_OrganizationId",
            table: "Invitations",
            columns: new[] { "DepartmentId", "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_DesignationId",
            table: "Invitations",
            column: "DesignationId");

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_Email",
            table: "Invitations",
            column: "Email");

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_Email_OrganizationId",
            table: "Invitations",
            columns: new[] { "Email", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_InvitedById",
            table: "Invitations",
            column: "InvitedById");

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_OrganizationId",
            table: "Invitations",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_ShiftId",
            table: "Invitations",
            column: "ShiftId");

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_Token",
            table: "Invitations",
            column: "Token",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_WorkWeekProfileId",
            table: "Invitations",
            column: "WorkWeekProfileId");

        migrationBuilder.CreateIndex(
            name: "IX_InvitationSupervisor_InvitationId_SupervisorId",
            table: "InvitationSupervisor",
            columns: new[] { "InvitationId", "SupervisorId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_InvitationSupervisor_SupervisorId",
            table: "InvitationSupervisor",
            column: "SupervisorId");

        migrationBuilder.CreateIndex(
            name: "IX_LabourWelfareFundConfigurations_OrganizationId_State",
            table: "LabourWelfareFundConfigurations",
            columns: new[] { "OrganizationId", "State" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LeaveBalances_EmployeeId",
            table: "LeaveBalances",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_LeaveBalances_OrganizationId_EmployeeId_LeaveType",
            table: "LeaveBalances",
            columns: new[] { "OrganizationId", "EmployeeId", "LeaveType" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LeavePolicies_BranchId",
            table: "LeavePolicies",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_LeavePolicies_OrganizationId_BranchId_Type",
            table: "LeavePolicies",
            columns: new[] { "OrganizationId", "BranchId", "Type" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL")
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_LeaveRequests_ApprovedById",
            table: "LeaveRequests",
            column: "ApprovedById");

        migrationBuilder.CreateIndex(
            name: "IX_LeaveRequests_BranchId_OrganizationId",
            table: "LeaveRequests",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_LeaveRequests_DepartmentId_OrganizationId",
            table: "LeaveRequests",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_LeaveRequests_EmployeeId",
            table: "LeaveRequests",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_LeaveRequests_OrganizationId_BranchId",
            table: "LeaveRequests",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_LeaveRequests_OrganizationId_DepartmentId",
            table: "LeaveRequests",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_LeaveRequests_ProofId",
            table: "LeaveRequests",
            column: "ProofId");

        migrationBuilder.CreateIndex(
            name: "IX_LeaveRequests_RejectedById",
            table: "LeaveRequests",
            column: "RejectedById");

        migrationBuilder.CreateIndex(
            name: "IX_LeaveTransactions_BranchId_OrganizationId",
            table: "LeaveTransactions",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_LeaveTransactions_DepartmentId_OrganizationId",
            table: "LeaveTransactions",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_LeaveTransactions_EmployeeId",
            table: "LeaveTransactions",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_LeaveTransactions_OrganizationId_BranchId",
            table: "LeaveTransactions",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_LeaveTransactions_OrganizationId_DepartmentId",
            table: "LeaveTransactions",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_LeaveTransactions_OrganizationId_EmployeeId",
            table: "LeaveTransactions",
            columns: new[] { "OrganizationId", "EmployeeId" });

        migrationBuilder.CreateIndex(
            name: "IX_LeaveTransactions_ReferenceId",
            table: "LeaveTransactions",
            column: "ReferenceId");

        migrationBuilder.CreateIndex(
            name: "IX_NotificationTemplates_BranchId",
            table: "NotificationTemplates",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_NotificationTemplates_OrganizationId_BranchId_EventType_Cha~",
            table: "NotificationTemplates",
            columns: new[] { "OrganizationId", "BranchId", "EventType", "Channel" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL")
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_OnboardingDispatches_CandidateOnboardingId",
            table: "OnboardingDispatches",
            column: "CandidateOnboardingId");

        migrationBuilder.CreateIndex(
            name: "IX_OnboardingDispatches_CompletedAt_NextAttemptAt",
            table: "OnboardingDispatches",
            columns: new[] { "CompletedAt", "NextAttemptAt" });

        migrationBuilder.CreateIndex(
            name: "IX_OnboardingTemplates_BranchId",
            table: "OnboardingTemplates",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_OnboardingTemplates_OrganizationId_BranchId_Type",
            table: "OnboardingTemplates",
            columns: new[] { "OrganizationId", "BranchId", "Type" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL AND \"IsDefault\" = TRUE")
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_OrganisationTaxDetails_OrganizationId",
            table: "OrganisationTaxDetails",
            column: "OrganizationId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OrganizationLeaveEncashmentSnapshots_BenefitScheduleId",
            table: "OrganizationLeaveEncashmentSnapshots",
            column: "BenefitScheduleId");

        migrationBuilder.CreateIndex(
            name: "IX_OrganizationLeaveEncashmentSnapshots_EmployeeId",
            table: "OrganizationLeaveEncashmentSnapshots",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_OrganizationLeaveEncashmentSnapshots_OrganizationId_Employe~",
            table: "OrganizationLeaveEncashmentSnapshots",
            columns: new[] { "OrganizationId", "EmployeeId", "ExitDate" },
            unique: true,
            filter: "\"State\" <> 'Released'");

        migrationBuilder.CreateIndex(
            name: "IX_OrganizationLeaveEncashmentSnapshots_OrganizationId_PaySlip~",
            table: "OrganizationLeaveEncashmentSnapshots",
            columns: new[] { "OrganizationId", "PaySlipId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OrganizationLeaveEncashmentSnapshots_PaySlipId",
            table: "OrganizationLeaveEncashmentSnapshots",
            column: "PaySlipId");

        migrationBuilder.CreateIndex(
            name: "IX_Organizations_OwnerId",
            table: "Organizations",
            column: "OwnerId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Organizations_Singleton",
            table: "Organizations",
            column: "Singleton",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OshLeaveRegisterEntries_BranchId",
            table: "OshLeaveRegisterEntries",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_OshLeaveRegisterEntries_EmployeeId",
            table: "OshLeaveRegisterEntries",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_OshLeaveRegisterEntries_OrganizationId_EmployeeId_Year_Revi~",
            table: "OshLeaveRegisterEntries",
            columns: new[] { "OrganizationId", "EmployeeId", "Year", "Revision" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OvertimePolicies_BranchId",
            table: "OvertimePolicies",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_OvertimePolicies_OrganizationId",
            table: "OvertimePolicies",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_OvertimePolicies_OrganizationId_BranchId",
            table: "OvertimePolicies",
            columns: new[] { "OrganizationId", "BranchId" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL")
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_PayDeductions_BranchId_OrganizationId",
            table: "PayDeductions",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_PayDeductions_DepartmentId_OrganizationId",
            table: "PayDeductions",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_PayDeductions_EmployeeId",
            table: "PayDeductions",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_PayDeductions_OrganizationId_BranchId",
            table: "PayDeductions",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_PayDeductions_OrganizationId_DepartmentId",
            table: "PayDeductions",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_PayDeductions_OrganizationId_EmployeeId_Date",
            table: "PayDeductions",
            columns: new[] { "OrganizationId", "EmployeeId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_PayDeductions_RevokedById",
            table: "PayDeductions",
            column: "RevokedById");

        migrationBuilder.CreateIndex(
            name: "IX_PayrollAdjustments_BranchId_OrganizationId",
            table: "PayrollAdjustments",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_PayrollAdjustments_DeductionComponentId",
            table: "PayrollAdjustments",
            column: "DeductionComponentId");

        migrationBuilder.CreateIndex(
            name: "IX_PayrollAdjustments_DepartmentId_OrganizationId",
            table: "PayrollAdjustments",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_PayrollAdjustments_EarningComponentId",
            table: "PayrollAdjustments",
            column: "EarningComponentId");

        migrationBuilder.CreateIndex(
            name: "IX_PayrollAdjustments_EmployeeId",
            table: "PayrollAdjustments",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_PayrollAdjustments_OrganizationId_BranchId",
            table: "PayrollAdjustments",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_PayrollAdjustments_OrganizationId_DepartmentId",
            table: "PayrollAdjustments",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_PayrollRuns_BranchId",
            table: "PayrollRuns",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_PayrollRuns_OrganizationId",
            table: "PayrollRuns",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_PaySchedules_OrganizationId",
            table: "PaySchedules",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_PayslipBranchAllocations_BranchId_OrganizationId",
            table: "PayslipBranchAllocations",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_PayslipBranchAllocations_DepartmentId_OrganizationId",
            table: "PayslipBranchAllocations",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_PayslipBranchAllocations_OrganizationId_BranchId",
            table: "PayslipBranchAllocations",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_PayslipBranchAllocations_OrganizationId_BranchId_SegmentEnd",
            table: "PayslipBranchAllocations",
            columns: new[] { "OrganizationId", "BranchId", "SegmentEnd" });

        migrationBuilder.CreateIndex(
            name: "IX_PayslipBranchAllocations_OrganizationId_DepartmentId",
            table: "PayslipBranchAllocations",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_PayslipBranchAllocations_PaySlipId",
            table: "PayslipBranchAllocations",
            column: "PaySlipId");

        migrationBuilder.CreateIndex(
            name: "IX_PayslipBranchAllocations_PaySlipLineItemId_SegmentStart_Bra~",
            table: "PayslipBranchAllocations",
            columns: new[] { "PaySlipLineItemId", "SegmentStart", "BranchId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PaySlipLineItems_OrganizationId",
            table: "PaySlipLineItems",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_PaySlipLineItems_PaySlipId",
            table: "PaySlipLineItems",
            column: "PaySlipId");

        migrationBuilder.CreateIndex(
            name: "IX_PaySlips_BankDetailId",
            table: "PaySlips",
            column: "BankDetailId");

        migrationBuilder.CreateIndex(
            name: "IX_PaySlips_BranchId_OrganizationId",
            table: "PaySlips",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_PaySlips_DepartmentId_OrganizationId",
            table: "PaySlips",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_PaySlips_EmployeeId",
            table: "PaySlips",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_PaySlips_EmployeeSeparationId",
            table: "PaySlips",
            column: "EmployeeSeparationId");

        migrationBuilder.CreateIndex(
            name: "IX_PaySlips_OrganizationId_BranchId",
            table: "PaySlips",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_PaySlips_OrganizationId_DepartmentId",
            table: "PaySlips",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_PaySlips_OrganizationId_EmployeeSeparationId",
            table: "PaySlips",
            columns: new[] { "OrganizationId", "EmployeeSeparationId" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL AND \"EmployeeSeparationId\" IS NOT NULL AND \"Status\" <> 3");

        migrationBuilder.CreateIndex(
            name: "IX_PaySlips_PayrollRunId",
            table: "PaySlips",
            column: "PayrollRunId");

        migrationBuilder.CreateIndex(
            name: "IX_PaySlips_SalaryId",
            table: "PaySlips",
            column: "SalaryId");

        migrationBuilder.CreateIndex(
            name: "IX_ProfessionalTaxConfigurations_OrganizationId_State",
            table: "ProfessionalTaxConfigurations",
            columns: new[] { "OrganizationId", "State" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProfessionalTaxSlabs_ProfessionalTaxConfigurationId",
            table: "ProfessionalTaxSlabs",
            column: "ProfessionalTaxConfigurationId");

        migrationBuilder.CreateIndex(
            name: "IX_ProfileImages_ContactId",
            table: "ProfileImages",
            column: "ContactId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProfileImages_DepartmentId",
            table: "ProfileImages",
            column: "DepartmentId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProfileImages_DesignationId",
            table: "ProfileImages",
            column: "DesignationId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProfileImages_EmployeeId",
            table: "ProfileImages",
            column: "EmployeeId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProfileImages_OrganizationId",
            table: "ProfileImages",
            column: "OrganizationId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProfileImages_UserId",
            table: "ProfileImages",
            column: "UserId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PublicHolidays_BranchId",
            table: "PublicHolidays",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_PublicHolidays_OrganizationId_Date",
            table: "PublicHolidays",
            columns: new[] { "OrganizationId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_PublicHolidays_OrganizationId_Date_Name",
            table: "PublicHolidays",
            columns: new[] { "OrganizationId", "Date", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PushSubscriptions_EmployeeId",
            table: "PushSubscriptions",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_PushSubscriptions_OrganizationId",
            table: "PushSubscriptions",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "idx_qrtz_eh_fired_time",
            schema: "public",
            table: "qrtz_execution_history",
            columns: new[] { "sched_name", "fired_time" });

        migrationBuilder.CreateIndex(
            name: "idx_qrtz_eh_inst",
            schema: "public",
            table: "qrtz_execution_history",
            columns: new[] { "sched_name", "instance_name" });

        migrationBuilder.CreateIndex(
            name: "idx_qrtz_ft_inst_job_req_rcvry",
            schema: "public",
            table: "qrtz_fired_triggers",
            columns: new[] { "sched_name", "instance_name", "requests_recovery" });

        migrationBuilder.CreateIndex(
            name: "idx_qrtz_ft_j_g",
            schema: "public",
            table: "qrtz_fired_triggers",
            columns: new[] { "sched_name", "job_name", "job_group" });

        migrationBuilder.CreateIndex(
            name: "idx_qrtz_ft_t_g",
            schema: "public",
            table: "qrtz_fired_triggers",
            columns: new[] { "sched_name", "trigger_name", "trigger_group" });

        migrationBuilder.CreateIndex(
            name: "idx_qrtz_j_g_n",
            schema: "public",
            table: "qrtz_job_details",
            columns: new[] { "sched_name", "job_group", "job_name" });

        migrationBuilder.CreateIndex(
            name: "idx_qrtz_mh_inst",
            schema: "public",
            table: "qrtz_misfire_history",
            columns: new[] { "sched_name", "instance_name" });

        migrationBuilder.CreateIndex(
            name: "idx_qrtz_mh_misfire_time",
            schema: "public",
            table: "qrtz_misfire_history",
            columns: new[] { "sched_name", "misfire_time" });

        migrationBuilder.CreateIndex(
            name: "idx_qrtz_t_c",
            schema: "public",
            table: "qrtz_triggers",
            columns: new[] { "sched_name", "calendar_name" });

        migrationBuilder.CreateIndex(
            name: "idx_qrtz_t_g_n",
            schema: "public",
            table: "qrtz_triggers",
            columns: new[] { "sched_name", "trigger_group", "trigger_name" });

        migrationBuilder.CreateIndex(
            name: "idx_qrtz_t_j",
            schema: "public",
            table: "qrtz_triggers",
            columns: new[] { "sched_name", "job_name", "job_group" });

        migrationBuilder.CreateIndex(
            name: "idx_qrtz_t_nft_st",
            schema: "public",
            table: "qrtz_triggers",
            columns: new[] { "sched_name", "trigger_state", "next_fire_time", "priority", "misfire_instr" },
            descending: new[] { false, false, false, true, false });

        migrationBuilder.CreateIndex(
            name: "IX_ReimbursementBalances_EmployeeId",
            table: "ReimbursementBalances",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_ReimbursementBalances_OrganizationId",
            table: "ReimbursementBalances",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_ReimbursementBalances_ReimbursementComponentId",
            table: "ReimbursementBalances",
            column: "ReimbursementComponentId");

        migrationBuilder.CreateIndex(
            name: "IX_ReimbursementClaims_ApprovedById",
            table: "ReimbursementClaims",
            column: "ApprovedById");

        migrationBuilder.CreateIndex(
            name: "IX_ReimbursementClaims_BranchId_OrganizationId",
            table: "ReimbursementClaims",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_ReimbursementClaims_DepartmentId_OrganizationId",
            table: "ReimbursementClaims",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_ReimbursementClaims_EmployeeId",
            table: "ReimbursementClaims",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_ReimbursementClaims_OrganizationId_BranchId",
            table: "ReimbursementClaims",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_ReimbursementClaims_OrganizationId_ClaimNumber",
            table: "ReimbursementClaims",
            columns: new[] { "OrganizationId", "ClaimNumber" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReimbursementClaims_OrganizationId_DepartmentId",
            table: "ReimbursementClaims",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_ReimbursementClaims_ProofFileId",
            table: "ReimbursementClaims",
            column: "ProofFileId");

        migrationBuilder.CreateIndex(
            name: "IX_ReimbursementClaims_ReimbursementComponentId",
            table: "ReimbursementClaims",
            column: "ReimbursementComponentId");

        migrationBuilder.CreateIndex(
            name: "IX_ReimbursementClaims_RejectedById",
            table: "ReimbursementClaims",
            column: "RejectedById");

        migrationBuilder.CreateIndex(
            name: "IX_ReimbursementClaims_ReservationBalanceId_OrganizationId",
            table: "ReimbursementClaims",
            columns: new[] { "ReservationBalanceId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_ReimbursementComponents_OrganizationId_DisplayName",
            table: "ReimbursementComponents",
            columns: new[] { "OrganizationId", "DisplayName" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RequestApprovalSteps_ApprovalRoundId",
            table: "RequestApprovalSteps",
            column: "ApprovalRoundId");

        migrationBuilder.CreateIndex(
            name: "IX_RequestApprovalSteps_ApproverEmployeeId",
            table: "RequestApprovalSteps",
            column: "ApproverEmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_RequestApprovalSteps_BranchId_OrganizationId",
            table: "RequestApprovalSteps",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_RequestApprovalSteps_DepartmentId_OrganizationId",
            table: "RequestApprovalSteps",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_RequestApprovalSteps_OrganizationId_ApprovalRoundId_Approve~",
            table: "RequestApprovalSteps",
            columns: new[] { "OrganizationId", "ApprovalRoundId", "ApproverEmployeeId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RequestApprovalSteps_OrganizationId_ApproverEmployeeId_Stat~",
            table: "RequestApprovalSteps",
            columns: new[] { "OrganizationId", "ApproverEmployeeId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_RequestApprovalSteps_OrganizationId_BranchId",
            table: "RequestApprovalSteps",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_RequestApprovalSteps_OrganizationId_DepartmentId",
            table: "RequestApprovalSteps",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_RequestDayAllocations_BranchId_OrganizationId",
            table: "RequestDayAllocations",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_RequestDayAllocations_DepartmentId_OrganizationId",
            table: "RequestDayAllocations",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_RequestDayAllocations_EmployeeId",
            table: "RequestDayAllocations",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_RequestDayAllocations_LeaveRequestId_Date",
            table: "RequestDayAllocations",
            columns: new[] { "LeaveRequestId", "Date" },
            unique: true,
            filter: "\"LeaveRequestId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_RequestDayAllocations_OrganizationId_BranchId",
            table: "RequestDayAllocations",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_RequestDayAllocations_OrganizationId_BranchId_Date",
            table: "RequestDayAllocations",
            columns: new[] { "OrganizationId", "BranchId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_RequestDayAllocations_OrganizationId_DepartmentId",
            table: "RequestDayAllocations",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_RequestDayAllocations_WfhRequestId_Date",
            table: "RequestDayAllocations",
            columns: new[] { "WfhRequestId", "Date" },
            unique: true,
            filter: "\"WfhRequestId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_ResignationPolicies_BranchId",
            table: "ResignationPolicies",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_ResignationPolicies_OrganizationId_BranchId",
            table: "ResignationPolicies",
            columns: new[] { "OrganizationId", "BranchId" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL")
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_ResignationRequests_ApprovedById",
            table: "ResignationRequests",
            column: "ApprovedById");

        migrationBuilder.CreateIndex(
            name: "IX_ResignationRequests_BranchId_OrganizationId",
            table: "ResignationRequests",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_ResignationRequests_DepartmentId_OrganizationId",
            table: "ResignationRequests",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_ResignationRequests_EmployeeId",
            table: "ResignationRequests",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_ResignationRequests_EmployeeSeparationId",
            table: "ResignationRequests",
            column: "EmployeeSeparationId",
            unique: true,
            filter: "\"EmployeeSeparationId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_ResignationRequests_OrganizationId_BranchId",
            table: "ResignationRequests",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_ResignationRequests_OrganizationId_BranchId_NoticeDate",
            table: "ResignationRequests",
            columns: new[] { "OrganizationId", "BranchId", "NoticeDate" });

        migrationBuilder.CreateIndex(
            name: "IX_ResignationRequests_OrganizationId_DepartmentId",
            table: "ResignationRequests",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_ResignationRequests_OrganizationId_EmployeeId",
            table: "ResignationRequests",
            columns: new[] { "OrganizationId", "EmployeeId" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL AND \"Status\" IN ('Pending', 'Approved', 'WithdrawalPending')");

        migrationBuilder.CreateIndex(
            name: "IX_ResignationRequests_RejectedById",
            table: "ResignationRequests",
            column: "RejectedById");

        migrationBuilder.CreateIndex(
            name: "IX_ResignationRequests_WithdrawalReviewedById",
            table: "ResignationRequests",
            column: "WithdrawalReviewedById");

        migrationBuilder.CreateIndex(
            name: "IX_RolePermissions_RoleId_PermissionName",
            table: "RolePermissions",
            columns: new[] { "RoleId", "PermissionName" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Roles_OrganizationId_Name",
            table: "Roles",
            columns: new[] { "OrganizationId", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Salaries_BranchId_OrganizationId",
            table: "Salaries",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_Salaries_DepartmentId_OrganizationId",
            table: "Salaries",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_Salaries_EmployeeId",
            table: "Salaries",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_Salaries_OrganizationId_BranchId",
            table: "Salaries",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_Salaries_OrganizationId_DepartmentId",
            table: "Salaries",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_Salaries_PreviousSalaryId",
            table: "Salaries",
            column: "PreviousSalaryId");

        migrationBuilder.CreateIndex(
            name: "IX_SalaryDeductions_DeductionComponentId",
            table: "SalaryDeductions",
            column: "DeductionComponentId");

        migrationBuilder.CreateIndex(
            name: "IX_SalaryDeductions_OrganizationId",
            table: "SalaryDeductions",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_SalaryDeductions_SalaryId_DeductionComponentId",
            table: "SalaryDeductions",
            columns: new[] { "SalaryId", "DeductionComponentId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SalaryEarnings_EarningComponentId",
            table: "SalaryEarnings",
            column: "EarningComponentId");

        migrationBuilder.CreateIndex(
            name: "IX_SalaryEarnings_OrganizationId",
            table: "SalaryEarnings",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_SalaryEarnings_SalaryId_EarningComponentId",
            table: "SalaryEarnings",
            columns: new[] { "SalaryId", "EarningComponentId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SalaryRevisions_BranchId_OrganizationId",
            table: "SalaryRevisions",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_SalaryRevisions_DepartmentId_OrganizationId",
            table: "SalaryRevisions",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_SalaryRevisions_EmployeeId",
            table: "SalaryRevisions",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_SalaryRevisions_OrganizationId_BranchId",
            table: "SalaryRevisions",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_SalaryRevisions_OrganizationId_DepartmentId",
            table: "SalaryRevisions",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_SalaryRevisions_OrganizationId_EmployeeId",
            table: "SalaryRevisions",
            columns: new[] { "OrganizationId", "EmployeeId" });

        migrationBuilder.CreateIndex(
            name: "IX_Shifts_BranchId",
            table: "Shifts",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_Shifts_OrganizationId",
            table: "Shifts",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveAllocations_LotId",
            table: "StatutoryLeaveAllocations",
            column: "LotId");

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveAllocations_OrganizationId_RequestId_LotId_Da~",
            table: "StatutoryLeaveAllocations",
            columns: new[] { "OrganizationId", "RequestId", "LotId", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveAllocations_RequestId",
            table: "StatutoryLeaveAllocations",
            column: "RequestId");

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveCashoutAllocations_CashoutId",
            table: "StatutoryLeaveCashoutAllocations",
            column: "CashoutId");

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveCashoutAllocations_LotId",
            table: "StatutoryLeaveCashoutAllocations",
            column: "LotId");

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveCashoutAllocations_OrganizationId_CashoutId_L~",
            table: "StatutoryLeaveCashoutAllocations",
            columns: new[] { "OrganizationId", "CashoutId", "LotId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveCashouts_BranchId",
            table: "StatutoryLeaveCashouts",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveCashouts_CoverageId",
            table: "StatutoryLeaveCashouts",
            column: "CoverageId");

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveCashouts_EmployeeId",
            table: "StatutoryLeaveCashouts",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveCashouts_OrganizationId_EmployeeId_AsOf_Kind_~",
            table: "StatutoryLeaveCashouts",
            columns: new[] { "OrganizationId", "EmployeeId", "AsOf", "Kind", "SourceRegime" },
            unique: true,
            filter: "\"Kind\" = 'Separation' AND \"State\" <> 'Released'")
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveCashouts_PaySlipId",
            table: "StatutoryLeaveCashouts",
            column: "PaySlipId");

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveCorrections_LotId",
            table: "StatutoryLeaveCorrections",
            column: "LotId");

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveLots_CoverageId",
            table: "StatutoryLeaveLots",
            column: "CoverageId");

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveLots_EmployeeId",
            table: "StatutoryLeaveLots",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveLots_OrganizationId_EmployeeId_PeriodStart",
            table: "StatutoryLeaveLots",
            columns: new[] { "OrganizationId", "EmployeeId", "PeriodStart" });

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveLots_OrganizationId_SharedFromLotId_Assessmen~",
            table: "StatutoryLeaveLots",
            columns: new[] { "OrganizationId", "SharedFromLotId", "AssessmentThrough" },
            unique: true,
            filter: "\"SharedFromLotId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveLots_SharedFromLotId",
            table: "StatutoryLeaveLots",
            column: "SharedFromLotId");

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveReviewIssues_BranchId",
            table: "StatutoryLeaveReviewIssues",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveReviewIssues_EmployeeId",
            table: "StatutoryLeaveReviewIssues",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_StatutoryLeaveReviewIssues_OrganizationId_EmployeeId_Assess~",
            table: "StatutoryLeaveReviewIssues",
            columns: new[] { "OrganizationId", "EmployeeId", "AssessmentYear", "Regime" },
            unique: true)
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_TimeSheets_BranchId_OrganizationId",
            table: "TimeSheets",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_TimeSheets_DepartmentId_OrganizationId",
            table: "TimeSheets",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_TimeSheets_EmployeeId_Date",
            table: "TimeSheets",
            columns: new[] { "EmployeeId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_TimeSheets_OrganizationId_BranchId",
            table: "TimeSheets",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_TimeSheets_OrganizationId_Date",
            table: "TimeSheets",
            columns: new[] { "OrganizationId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_TimeSheets_OrganizationId_DepartmentId",
            table: "TimeSheets",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_TimeSheets_OrganizationId_EmployeeId_Date",
            table: "TimeSheets",
            columns: new[] { "OrganizationId", "EmployeeId", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserRoles_BranchId_OrganizationId",
            table: "UserRoles",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_UserRoles_DepartmentId_BranchId_OrganizationId",
            table: "UserRoles",
            columns: new[] { "DepartmentId", "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_UserRoles_OrganizationId_UserId",
            table: "UserRoles",
            columns: new[] { "OrganizationId", "UserId" });

        migrationBuilder.CreateIndex(
            name: "IX_UserRoles_OrganizationId_UserId_RoleId_BranchId_DepartmentI~",
            table: "UserRoles",
            columns: new[] { "OrganizationId", "UserId", "RoleId", "BranchId", "DepartmentId", "DirectReportsOnly" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL")
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_UserRoles_RoleId_OrganizationId",
            table: "UserRoles",
            columns: new[] { "RoleId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_UserRoles_UserId",
            table: "UserRoles",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Users_ClerkId",
            table: "Users",
            column: "ClerkId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Users_Email",
            table: "Users",
            column: "Email",
            unique: true,
            filter: "\"DeletedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Users_OrganizationId",
            table: "Users",
            column: "OrganizationId");

        migrationBuilder.CreateIndex(
            name: "IX_WfhBalances_EmployeeId",
            table: "WfhBalances",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_WfhBalances_OrganizationId_EmployeeId_PeriodStart_PeriodEnd",
            table: "WfhBalances",
            columns: new[] { "OrganizationId", "EmployeeId", "PeriodStart", "PeriodEnd" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_WfhPolicies_BranchId",
            table: "WfhPolicies",
            column: "BranchId");

        migrationBuilder.CreateIndex(
            name: "IX_WfhPolicies_OrganizationId_BranchId",
            table: "WfhPolicies",
            columns: new[] { "OrganizationId", "BranchId" },
            unique: true,
            filter: "\"DeletedAt\" IS NULL")
            .Annotation("Npgsql:NullsDistinct", false);

        migrationBuilder.CreateIndex(
            name: "IX_WfhRequestAllocations_OrganizationId_WfhRequestId_WfhBalanc~",
            table: "WfhRequestAllocations",
            columns: new[] { "OrganizationId", "WfhRequestId", "WfhBalanceId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WfhRequestAllocations_WfhBalanceId",
            table: "WfhRequestAllocations",
            column: "WfhBalanceId");

        migrationBuilder.CreateIndex(
            name: "IX_WfhRequestAllocations_WfhRequestId",
            table: "WfhRequestAllocations",
            column: "WfhRequestId");

        migrationBuilder.CreateIndex(
            name: "IX_WfhRequests_ApprovedById",
            table: "WfhRequests",
            column: "ApprovedById");

        migrationBuilder.CreateIndex(
            name: "IX_WfhRequests_BranchId_OrganizationId",
            table: "WfhRequests",
            columns: new[] { "BranchId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_WfhRequests_DepartmentId_OrganizationId",
            table: "WfhRequests",
            columns: new[] { "DepartmentId", "OrganizationId" });

        migrationBuilder.CreateIndex(
            name: "IX_WfhRequests_EmployeeId",
            table: "WfhRequests",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_WfhRequests_OrganizationId_BranchId",
            table: "WfhRequests",
            columns: new[] { "OrganizationId", "BranchId" });

        migrationBuilder.CreateIndex(
            name: "IX_WfhRequests_OrganizationId_DepartmentId",
            table: "WfhRequests",
            columns: new[] { "OrganizationId", "DepartmentId" });

        migrationBuilder.CreateIndex(
            name: "IX_WfhRequests_OrganizationId_EmployeeId_StartDate_EndDate",
            table: "WfhRequests",
            columns: new[] { "OrganizationId", "EmployeeId", "StartDate", "EndDate" });

        migrationBuilder.CreateIndex(
            name: "IX_WfhRequests_OrganizationId_Status",
            table: "WfhRequests",
            columns: new[] { "OrganizationId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_WfhRequests_RejectedById",
            table: "WfhRequests",
            column: "RejectedById");

        migrationBuilder.CreateIndex(
            name: "IX_WorkWeekProfiles_BranchId1",
            table: "WorkWeekProfiles",
            column: "BranchId1");

        migrationBuilder.CreateIndex(
            name: "IX_WorkWeekProfiles_OrganizationId_Name",
            table: "WorkWeekProfiles",
            columns: new[] { "OrganizationId", "Name" },
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_Addresses_Branches_BranchId",
            table: "Addresses",
            column: "BranchId",
            principalTable: "Branches",
            principalColumn: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_Addresses_Employees_EmployeeId",
            table: "Addresses",
            column: "EmployeeId",
            principalTable: "Employees",
            principalColumn: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_Addresses_Organizations_OrganizationId",
            table: "Addresses",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_AgentSessions_Employees_EmployeeId",
            table: "AgentSessions",
            column: "EmployeeId",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_AgentSessions_Organizations_OrganizationId",
            table: "AgentSessions",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_AnnouncementAudienceGroups_Announcements_AnnouncementId",
            table: "AnnouncementAudienceGroups",
            column: "AnnouncementId",
            principalTable: "Announcements",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_AnnouncementBranchTargets_Announcements_AnnouncementId",
            table: "AnnouncementBranchTargets",
            column: "AnnouncementId",
            principalTable: "Announcements",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_AnnouncementBranchTargets_Branches_BranchId",
            table: "AnnouncementBranchTargets",
            column: "BranchId",
            principalTable: "Branches",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AnnouncementDepartmentTargets_Announcements_AnnouncementId",
            table: "AnnouncementDepartmentTargets",
            column: "AnnouncementId",
            principalTable: "Announcements",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_AnnouncementDepartmentTargets_Departments_DepartmentId",
            table: "AnnouncementDepartmentTargets",
            column: "DepartmentId",
            principalTable: "Departments",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AnnouncementDesignationTargets_Announcements_AnnouncementId",
            table: "AnnouncementDesignationTargets",
            column: "AnnouncementId",
            principalTable: "Announcements",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_AnnouncementDesignationTargets_Designations_DesignationId",
            table: "AnnouncementDesignationTargets",
            column: "DesignationId",
            principalTable: "Designations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AnnouncementReceipts_Announcements_AnnouncementId",
            table: "AnnouncementReceipts",
            column: "AnnouncementId",
            principalTable: "Announcements",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_AnnouncementReceipts_Employees_EmployeeId",
            table: "AnnouncementReceipts",
            column: "EmployeeId",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Announcements_Employees_AuthorEmployeeId",
            table: "Announcements",
            column: "AuthorEmployeeId",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_ApprovalConfigurations_Branches_BranchId",
            table: "ApprovalConfigurations",
            column: "BranchId",
            principalTable: "Branches",
            principalColumn: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_ApprovalConfigurations_Departments_DepartmentId",
            table: "ApprovalConfigurations",
            column: "DepartmentId",
            principalTable: "Departments",
            principalColumn: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_ApprovalConfigurations_Employees_EmployeeId",
            table: "ApprovalConfigurations",
            column: "EmployeeId",
            principalTable: "Employees",
            principalColumn: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_ApprovalRounds_AttendanceRegularizationRequests_Regularizat~",
            table: "ApprovalRounds",
            column: "RegularizationRequestId",
            principalTable: "AttendanceRegularizationRequests",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_ApprovalRounds_Branches_BranchId_OrganizationId",
            table: "ApprovalRounds",
            columns: new[] { "BranchId", "OrganizationId" },
            principalTable: "Branches",
            principalColumns: new[] { "Id", "OrganizationId" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_ApprovalRounds_Departments_DepartmentId_OrganizationId",
            table: "ApprovalRounds",
            columns: new[] { "DepartmentId", "OrganizationId" },
            principalTable: "Departments",
            principalColumns: new[] { "Id", "OrganizationId" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_ApprovalRounds_Employees_EmployeeId",
            table: "ApprovalRounds",
            column: "EmployeeId",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_ApprovalRounds_LeaveRequests_LeaveRequestId",
            table: "ApprovalRounds",
            column: "LeaveRequestId",
            principalTable: "LeaveRequests",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_ApprovalRounds_ReimbursementClaims_ReimbursementClaimId",
            table: "ApprovalRounds",
            column: "ReimbursementClaimId",
            principalTable: "ReimbursementClaims",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_ApprovalRounds_ResignationRequests_ResignationRequestId",
            table: "ApprovalRounds",
            column: "ResignationRequestId",
            principalTable: "ResignationRequests",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_ApprovalRounds_WfhRequests_WfhRequestId",
            table: "ApprovalRounds",
            column: "WfhRequestId",
            principalTable: "WfhRequests",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AttendancePolicies_Branches_BranchId",
            table: "AttendancePolicies",
            column: "BranchId",
            principalTable: "Branches",
            principalColumn: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_AttendancePolicies_Organizations_OrganizationId",
            table: "AttendancePolicies",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_AttendanceRegularizationRequests_AttendanceSessions_Resulti~",
            table: "AttendanceRegularizationRequests",
            columns: new[] { "ResultingSessionId", "OrganizationId" },
            principalTable: "AttendanceSessions",
            principalColumns: new[] { "Id", "OrganizationId" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AttendanceRegularizationRequests_AttendanceSessions_Session~",
            table: "AttendanceRegularizationRequests",
            column: "SessionId",
            principalTable: "AttendanceSessions",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AttendanceRegularizationRequests_Branches_BranchId_Organiza~",
            table: "AttendanceRegularizationRequests",
            columns: new[] { "BranchId", "OrganizationId" },
            principalTable: "Branches",
            principalColumns: new[] { "Id", "OrganizationId" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AttendanceRegularizationRequests_Departments_DepartmentId_O~",
            table: "AttendanceRegularizationRequests",
            columns: new[] { "DepartmentId", "OrganizationId" },
            principalTable: "Departments",
            principalColumns: new[] { "Id", "OrganizationId" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AttendanceRegularizationRequests_Employees_ApprovedById",
            table: "AttendanceRegularizationRequests",
            column: "ApprovedById",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AttendanceRegularizationRequests_Employees_EmployeeId",
            table: "AttendanceRegularizationRequests",
            column: "EmployeeId",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AttendanceRegularizationRequests_Employees_RejectedById",
            table: "AttendanceRegularizationRequests",
            column: "RejectedById",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AttendanceRegularizationRequests_Organizations_Organization~",
            table: "AttendanceRegularizationRequests",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AttendanceSessions_Branches_BranchId_OrganizationId",
            table: "AttendanceSessions",
            columns: new[] { "BranchId", "OrganizationId" },
            principalTable: "Branches",
            principalColumns: new[] { "Id", "OrganizationId" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AttendanceSessions_Departments_DepartmentId_OrganizationId",
            table: "AttendanceSessions",
            columns: new[] { "DepartmentId", "OrganizationId" },
            principalTable: "Departments",
            principalColumns: new[] { "Id", "OrganizationId" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_AttendanceSessions_Employees_EmployeeId",
            table: "AttendanceSessions",
            column: "EmployeeId",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_AttendanceSessions_Organizations_OrganizationId",
            table: "AttendanceSessions",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_AuditLogs_Employees_EmployeeId",
            table: "AuditLogs",
            column: "EmployeeId",
            principalTable: "Employees",
            principalColumn: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_AuditLogs_Organizations_OrganizationId",
            table: "AuditLogs",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_AuditLogs_Users_UserId",
            table: "AuditLogs",
            column: "UserId",
            principalTable: "Users",
            principalColumn: "Id");

        migrationBuilder.AddForeignKey(
            name: "FK_BankDetails_Employees_EmployeeId",
            table: "BankDetails",
            column: "EmployeeId",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_BankDetails_Organizations_OrganizationId",
            table: "BankDetails",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_BenefitComponents_Organizations_OrganizationId",
            table: "BenefitComponents",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_BranchCronExecutions_Branches_BranchId",
            table: "BranchCronExecutions",
            column: "BranchId",
            principalTable: "Branches",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_BranchDocumentRequirements_Branches_BranchId",
            table: "BranchDocumentRequirements",
            column: "BranchId",
            principalTable: "Branches",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_BranchEmployeeCodeSequences_Branches_BranchId",
            table: "BranchEmployeeCodeSequences",
            column: "BranchId",
            principalTable: "Branches",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_BranchEmployeeCodeSequences_Organizations_OrganizationId",
            table: "BranchEmployeeCodeSequences",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Branches_Organizations_OrganizationId",
            table: "Branches",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Branches_WorkWeekProfiles_WorkWeekProfileId",
            table: "Branches",
            column: "WorkWeekProfileId",
            principalTable: "WorkWeekProfiles",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_CandidateDocuments_CandidateOnboardings_CandidateOnboarding~",
            table: "CandidateDocuments",
            column: "CandidateOnboardingId",
            principalTable: "CandidateOnboardings",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_CandidateDocuments_Employees_VerifiedById",
            table: "CandidateDocuments",
            column: "VerifiedById",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_CandidateDocuments_Files_FileId",
            table: "CandidateDocuments",
            column: "FileId",
            principalTable: "Files",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_CandidateOnboardings_Departments_DepartmentId",
            table: "CandidateOnboardings",
            column: "DepartmentId",
            principalTable: "Departments",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_CandidateOnboardings_Designations_DesignationId",
            table: "CandidateOnboardings",
            column: "DesignationId",
            principalTable: "Designations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_CandidateOnboardings_Employees_ConvertedEmployeeId",
            table: "CandidateOnboardings",
            column: "ConvertedEmployeeId",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_CandidateOnboardings_Employees_CreatedById",
            table: "CandidateOnboardings",
            column: "CreatedById",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_CandidateOnboardings_Invitations_InvitationId",
            table: "CandidateOnboardings",
            column: "InvitationId",
            principalTable: "Invitations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_CandidateOnboardings_Shifts_ShiftId",
            table: "CandidateOnboardings",
            column: "ShiftId",
            principalTable: "Shifts",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_CandidateOnboardings_WorkWeekProfiles_WorkWeekProfileId",
            table: "CandidateOnboardings",
            column: "WorkWeekProfileId",
            principalTable: "WorkWeekProfiles",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Contacts_Employees_EmployeeId",
            table: "Contacts",
            column: "EmployeeId",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Contacts_Organizations_OrganizationId",
            table: "Contacts",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Contacts_Organizations_TargetOrganizationId",
            table: "Contacts",
            column: "TargetOrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Contacts_Users_UserId",
            table: "Contacts",
            column: "UserId",
            principalTable: "Users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_DailyProductivityLogs_Departments_DepartmentId_Organization~",
            table: "DailyProductivityLogs",
            columns: new[] { "DepartmentId", "OrganizationId" },
            principalTable: "Departments",
            principalColumns: new[] { "Id", "OrganizationId" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_DailyProductivityLogs_Employees_EmployeeId",
            table: "DailyProductivityLogs",
            column: "EmployeeId",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_DailyProductivityLogs_Organizations_OrganizationId",
            table: "DailyProductivityLogs",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_DeductionComponents_Organizations_OrganizationId",
            table: "DeductionComponents",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Departments_Organizations_OrganizationId",
            table: "Departments",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Designations_Organizations_OrganizationId",
            table: "Designations",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_EarnedLeaveBenefitCheckpoints_Employees_EmployeeId",
            table: "EarnedLeaveBenefitCheckpoints",
            column: "EmployeeId",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_EarnedLeaveCoverages_Employees_EmployeeId",
            table: "EarnedLeaveCoverages",
            column: "EmployeeId",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_EarnedLeaveDayFacts_Employees_EmployeeId",
            table: "EarnedLeaveDayFacts",
            column: "EmployeeId",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_EarningComponents_Organizations_OrganizationId",
            table: "EarningComponents",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_EmployeeAssignments_Employees_EmployeeId_OrganizationId",
            table: "EmployeeAssignments",
            columns: new[] { "EmployeeId", "OrganizationId" },
            principalTable: "Employees",
            principalColumns: new[] { "Id", "OrganizationId" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_EmployeeAssignments_Shifts_ShiftId",
            table: "EmployeeAssignments",
            column: "ShiftId",
            principalTable: "Shifts",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_EmployeeAssignments_WorkWeekProfiles_WorkWeekProfileId",
            table: "EmployeeAssignments",
            column: "WorkWeekProfileId",
            principalTable: "WorkWeekProfiles",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_EmployeeFbpDeclarations_Employees_EmployeeId",
            table: "EmployeeFbpDeclarations",
            column: "EmployeeId",
            principalTable: "Employees",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_EmployeeFbpDeclarations_Organizations_OrganizationId",
            table: "EmployeeFbpDeclarations",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Employees_Organizations_OrganizationId",
            table: "Employees",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Employees_Users_UserId",
            table: "Employees",
            column: "UserId",
            principalTable: "Users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_EmployeeSeparations_Organizations_OrganizationId",
            table: "EmployeeSeparations",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_EpfConfigurations_Organizations_OrganizationId",
            table: "EpfConfigurations",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_EsiConfigurations_Organizations_OrganizationId",
            table: "EsiConfigurations",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Files_Organizations_OrganizationId",
            table: "Files",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_InvestmentDeclarationItems_InvestmentDeclarations_Investmen~",
            table: "InvestmentDeclarationItems",
            column: "InvestmentDeclarationId",
            principalTable: "InvestmentDeclarations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_InvestmentDeclarations_Organizations_OrganizationId",
            table: "InvestmentDeclarations",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_InvitationRole_Invitations_InvitationId",
            table: "InvitationRole",
            column: "InvitationId",
            principalTable: "Invitations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_InvitationRole_Roles_RoleId",
            table: "InvitationRole",
            column: "RoleId",
            principalTable: "Roles",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Invitations_Organizations_OrganizationId",
            table: "Invitations",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Invitations_Shifts_ShiftId",
            table: "Invitations",
            column: "ShiftId",
            principalTable: "Shifts",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Invitations_Users_InvitedById",
            table: "Invitations",
            column: "InvitedById",
            principalTable: "Users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_Invitations_WorkWeekProfiles_WorkWeekProfileId",
            table: "Invitations",
            column: "WorkWeekProfileId",
            principalTable: "WorkWeekProfiles",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_LabourWelfareFundConfigurations_Organizations_OrganizationId",
            table: "LabourWelfareFundConfigurations",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_LeaveBalances_Organizations_OrganizationId",
            table: "LeaveBalances",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_LeavePolicies_Organizations_OrganizationId",
            table: "LeavePolicies",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_LeaveRequests_Organizations_OrganizationId",
            table: "LeaveRequests",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_LeaveTransactions_Organizations_OrganizationId",
            table: "LeaveTransactions",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_NotificationTemplates_Organizations_OrganizationId",
            table: "NotificationTemplates",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_OrganisationTaxDetails_Organizations_OrganizationId",
            table: "OrganisationTaxDetails",
            column: "OrganizationId",
            principalTable: "Organizations",
            principalColumn: "Id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "FK_OrganizationLeaveEncashmentSnapshots_PaySlips_PaySlipId",
            table: "OrganizationLeaveEncashmentSnapshots",
            column: "PaySlipId",
            principalTable: "PaySlips",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_Organizations_Users_OwnerId",
            table: "Organizations",
            column: "OwnerId",
            principalTable: "Users",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        AddDatabaseGuards(migrationBuilder);
        AddWorkflowGuards(migrationBuilder);
        AddRegularizationGuards(migrationBuilder);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        RemoveRegularizationGuards(migrationBuilder);
        RemoveWorkflowGuards(migrationBuilder);
        RemoveDatabaseGuards(migrationBuilder);

        migrationBuilder.DropForeignKey(
            name: "FK_WorkWeekProfiles_Branches_BranchId1",
            table: "WorkWeekProfiles");

        migrationBuilder.DropForeignKey(
            name: "FK_Users_Organizations_OrganizationId",
            table: "Users");

        migrationBuilder.DropTable(
            name: "Addresses");

        migrationBuilder.DropTable(
            name: "AgentSessions");

        migrationBuilder.DropTable(
            name: "AnnouncementBranchTargets");

        migrationBuilder.DropTable(
            name: "AnnouncementDepartmentTargets");

        migrationBuilder.DropTable(
            name: "AnnouncementDesignationTargets");

        migrationBuilder.DropTable(
            name: "AnnouncementReceipts");

        migrationBuilder.DropTable(
            name: "ApprovalConfigurations");

        migrationBuilder.DropTable(
            name: "AttendancePolicies");

        migrationBuilder.DropTable(
            name: "AuditLogs");

        migrationBuilder.DropTable(
            name: "BenefitComponents");

        migrationBuilder.DropTable(
            name: "BranchCronExecutions");

        migrationBuilder.DropTable(
            name: "BranchEmployeeCodeSequences");

        migrationBuilder.DropTable(
            name: "CandidateDocuments");

        migrationBuilder.DropTable(
            name: "CandidatePortalActivities");

        migrationBuilder.DropTable(
            name: "Contacts");

        migrationBuilder.DropTable(
            name: "DailyProductivityLogs");

        migrationBuilder.DropTable(
            name: "EarnedLeaveBenefitCheckpoints");

        migrationBuilder.DropTable(
            name: "EarnedLeaveDayFacts");

        migrationBuilder.DropTable(
            name: "EmployeeAssignments");

        migrationBuilder.DropTable(
            name: "EmployeeFbpDeclarations");

        migrationBuilder.DropTable(
            name: "EmployeeSupervisors");

        migrationBuilder.DropTable(
            name: "EpfConfigurations");

        migrationBuilder.DropTable(
            name: "EsiConfigurations");

        migrationBuilder.DropTable(
            name: "InAppNotifications");

        migrationBuilder.DropTable(
            name: "InvestmentDeclarationItems");

        migrationBuilder.DropTable(
            name: "InvitationRole");

        migrationBuilder.DropTable(
            name: "InvitationSupervisor");

        migrationBuilder.DropTable(
            name: "LabourWelfareFundConfigurations");

        migrationBuilder.DropTable(
            name: "LeaveBalances");

        migrationBuilder.DropTable(
            name: "LeavePolicies");

        migrationBuilder.DropTable(
            name: "LeaveTransactions");

        migrationBuilder.DropTable(
            name: "NotificationTemplates");

        migrationBuilder.DropTable(
            name: "OnboardingDispatches");

        migrationBuilder.DropTable(
            name: "OrganisationTaxDetails");

        migrationBuilder.DropTable(
            name: "OrganizationLeaveEncashmentSnapshots");

        migrationBuilder.DropTable(
            name: "OshLeaveRegisterEntries");

        migrationBuilder.DropTable(
            name: "OvertimePolicies");

        migrationBuilder.DropTable(
            name: "PayDeductions");

        migrationBuilder.DropTable(
            name: "PayrollAdjustments");

        migrationBuilder.DropTable(
            name: "PaySchedules");

        migrationBuilder.DropTable(
            name: "PayslipBranchAllocations");

        migrationBuilder.DropTable(
            name: "ProfessionalTaxSlabs");

        migrationBuilder.DropTable(
            name: "ProfileImages");

        migrationBuilder.DropTable(
            name: "PublicHolidays");

        migrationBuilder.DropTable(
            name: "PushSubscriptions");

        migrationBuilder.DropTable(
            name: "qrtz_blob_triggers",
            schema: "public");

        migrationBuilder.DropTable(
            name: "qrtz_calendars",
            schema: "public");

        migrationBuilder.DropTable(
            name: "qrtz_cron_triggers",
            schema: "public");

        migrationBuilder.DropTable(
            name: "qrtz_execution_history",
            schema: "public");

        migrationBuilder.DropTable(
            name: "qrtz_fired_triggers",
            schema: "public");

        migrationBuilder.DropTable(
            name: "qrtz_locks",
            schema: "public");

        migrationBuilder.DropTable(
            name: "qrtz_misfire_history",
            schema: "public");

        migrationBuilder.DropTable(
            name: "qrtz_paused_job_grps",
            schema: "public");

        migrationBuilder.DropTable(
            name: "qrtz_paused_trigger_grps",
            schema: "public");

        migrationBuilder.DropTable(
            name: "qrtz_scheduler_state",
            schema: "public");

        migrationBuilder.DropTable(
            name: "qrtz_simple_triggers",
            schema: "public");

        migrationBuilder.DropTable(
            name: "qrtz_simprop_triggers",
            schema: "public");

        migrationBuilder.DropTable(
            name: "RequestApprovalSteps");

        migrationBuilder.DropTable(
            name: "RequestDayAllocations");

        migrationBuilder.DropTable(
            name: "ResignationPolicies");

        migrationBuilder.DropTable(
            name: "RolePermissions");

        migrationBuilder.DropTable(
            name: "SalaryDeductions");

        migrationBuilder.DropTable(
            name: "SalaryEarnings");

        migrationBuilder.DropTable(
            name: "SalaryRevisions");

        migrationBuilder.DropTable(
            name: "StatutoryLeaveAllocations");

        migrationBuilder.DropTable(
            name: "StatutoryLeaveCashoutAllocations");

        migrationBuilder.DropTable(
            name: "StatutoryLeaveCorrections");

        migrationBuilder.DropTable(
            name: "StatutoryLeaveReviewIssues");

        migrationBuilder.DropTable(
            name: "SystemAiConfigurations");

        migrationBuilder.DropTable(
            name: "TimeSheets");

        migrationBuilder.DropTable(
            name: "UserRoles");

        migrationBuilder.DropTable(
            name: "WfhPolicies");

        migrationBuilder.DropTable(
            name: "WfhRequestAllocations");

        migrationBuilder.DropTable(
            name: "AnnouncementAudienceGroups");

        migrationBuilder.DropTable(
            name: "InvestmentDeclarations");

        migrationBuilder.DropTable(
            name: "EarnedLeaveBenefitSchedules");

        migrationBuilder.DropTable(
            name: "PaySlipLineItems");

        migrationBuilder.DropTable(
            name: "ProfessionalTaxConfigurations");

        migrationBuilder.DropTable(
            name: "qrtz_triggers",
            schema: "public");

        migrationBuilder.DropTable(
            name: "ApprovalRounds");

        migrationBuilder.DropTable(
            name: "DeductionComponents");

        migrationBuilder.DropTable(
            name: "EarningComponents");

        migrationBuilder.DropTable(
            name: "StatutoryLeaveCashouts");

        migrationBuilder.DropTable(
            name: "StatutoryLeaveLots");

        migrationBuilder.DropTable(
            name: "Roles");

        migrationBuilder.DropTable(
            name: "WfhBalances");

        migrationBuilder.DropTable(
            name: "Announcements");

        migrationBuilder.DropTable(
            name: "qrtz_job_details",
            schema: "public");

        migrationBuilder.DropTable(
            name: "AttendanceRegularizationRequests");

        migrationBuilder.DropTable(
            name: "LeaveRequests");

        migrationBuilder.DropTable(
            name: "ReimbursementClaims");

        migrationBuilder.DropTable(
            name: "ResignationRequests");

        migrationBuilder.DropTable(
            name: "WfhRequests");

        migrationBuilder.DropTable(
            name: "PaySlips");

        migrationBuilder.DropTable(
            name: "EarnedLeaveCoverages");

        migrationBuilder.DropTable(
            name: "AttendanceSessions");

        migrationBuilder.DropTable(
            name: "Files");

        migrationBuilder.DropTable(
            name: "ReimbursementBalances");

        migrationBuilder.DropTable(
            name: "BankDetails");

        migrationBuilder.DropTable(
            name: "EmployeeSeparations");

        migrationBuilder.DropTable(
            name: "PayrollRuns");

        migrationBuilder.DropTable(
            name: "Salaries");

        migrationBuilder.DropTable(
            name: "BranchDocumentRequirements");

        migrationBuilder.DropTable(
            name: "CandidateOnboardings");

        migrationBuilder.DropTable(
            name: "ReimbursementComponents");

        migrationBuilder.DropTable(
            name: "Employees");

        migrationBuilder.DropTable(
            name: "Invitations");

        migrationBuilder.DropTable(
            name: "OnboardingTemplates");

        migrationBuilder.DropTable(
            name: "Designations");

        migrationBuilder.DropTable(
            name: "Shifts");

        migrationBuilder.DropTable(
            name: "Departments");

        migrationBuilder.DropTable(
            name: "Branches");

        migrationBuilder.DropTable(
            name: "WorkWeekProfiles");

        migrationBuilder.DropTable(
            name: "Organizations");

        migrationBuilder.DropTable(
            name: "Users");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:PostgresExtension:postgis", ",,");
    }
}
