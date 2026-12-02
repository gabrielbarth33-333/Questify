using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable S138, CA1861

namespace Questify.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class CreateActivities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            ArgumentNullException.ThrowIfNull(migrationBuilder);

            migrationBuilder.CreateTable(
                name: "activities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    category = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    weight = table.Column<short>(type: "smallint", nullable: false),
                    difficulty = table.Column<short>(type: "smallint", nullable: false),
                    estimated_duration_minutes = table.Column<int>(type: "integer", nullable: true),
                    xp_reward = table.Column<int>(type: "integer", nullable: false),
                    recurrence_type = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    recurrence_start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    recurrence_end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    recurrence_days_of_week = table.Column<short>(type: "smallint", nullable: false),
                    recurrence_day_of_month = table.Column<short>(type: "smallint", nullable: true),
                    status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "Active"),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    archived_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    group_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_activities", x => x.id);
                    table.CheckConstraint("ck_activities_archived_at_matches_status", "(\"status\" = 'Archived' AND \"archived_at\" IS NOT NULL) OR (\"status\" <> 'Archived' AND \"archived_at\" IS NULL)");
                    table.CheckConstraint("ck_activities_category", "\"category\" IN ('None', 'Studies', 'Health', 'Work', 'Personal', 'Leisure', 'Other')");
                    table.CheckConstraint("ck_activities_difficulty_between_1_and_5", "\"difficulty\" BETWEEN 1 AND 5");
                    table.CheckConstraint("ck_activities_estimated_duration_between_1_and_1440", "\"estimated_duration_minutes\" IS NULL OR \"estimated_duration_minutes\" BETWEEN 1 AND 1440");
                    table.CheckConstraint("ck_activities_none_recurrence_has_no_end", "\"recurrence_type\" <> 'None' OR \"recurrence_end_date\" IS NULL");
                    table.CheckConstraint("ck_activities_owner_xor_group", "(\"owner_user_id\" IS NOT NULL) <> (\"group_id\" IS NOT NULL)");
                    table.CheckConstraint("ck_activities_recurrence_consistency", "(\"recurrence_type\" = 'Weekly' AND \"recurrence_days_of_week\" BETWEEN 1 AND 127 AND \"recurrence_day_of_month\" IS NULL) OR (\"recurrence_type\" = 'Monthly' AND \"recurrence_day_of_month\" IS NOT NULL AND \"recurrence_days_of_week\" = 0) OR (\"recurrence_type\" IN ('None', 'Daily') AND \"recurrence_days_of_week\" = 0 AND \"recurrence_day_of_month\" IS NULL)");
                    table.CheckConstraint("ck_activities_recurrence_day_of_month", "\"recurrence_day_of_month\" IS NULL OR \"recurrence_day_of_month\" BETWEEN 1 AND 31");
                    table.CheckConstraint("ck_activities_recurrence_days_bitmask", "\"recurrence_days_of_week\" = 0 OR \"recurrence_days_of_week\" BETWEEN 1 AND 127");
                    table.CheckConstraint("ck_activities_recurrence_end_after_start", "\"recurrence_end_date\" IS NULL OR \"recurrence_end_date\" >= \"recurrence_start_date\"");
                    table.CheckConstraint("ck_activities_recurrence_type", "\"recurrence_type\" IN ('None', 'Daily', 'Weekly', 'Monthly')");
                    table.CheckConstraint("ck_activities_status", "\"status\" IN ('None', 'Active', 'Archived')");
                    table.CheckConstraint("ck_activities_title_min_length", "char_length(trim(\"title\")) >= 3");
                    table.CheckConstraint("ck_activities_weight_between_1_and_5", "\"weight\" BETWEEN 1 AND 5");
                    table.CheckConstraint("ck_activities_xp_reward_between_1_and_100", "\"xp_reward\" BETWEEN 1 AND 100");
                    table.ForeignKey(
                        name: "fk_activities_users_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_activities_users_owner_user_id",
                        column: x => x.owner_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "activity_evaluations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_weight = table.Column<short>(type: "smallint", nullable: false),
                    requested_difficulty = table.Column<short>(type: "smallint", nullable: false),
                    accepted_weight = table.Column<short>(type: "smallint", nullable: false),
                    accepted_difficulty = table.Column<short>(type: "smallint", nullable: false),
                    was_adjusted = table.Column<bool>(type: "boolean", nullable: false),
                    justification = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    confidence = table.Column<decimal>(type: "numeric(3,2)", nullable: true),
                    provider = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    model_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    criteria_version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    input_hash = table.Column<string>(type: "char(64)", nullable: false),
                    xp_reward_calculated = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    activity_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_activity_evaluations", x => x.id);
                    table.CheckConstraint("ck_activity_evaluations_accepted_difficulty_between_1_and_5", "\"accepted_difficulty\" BETWEEN 1 AND 5");
                    table.CheckConstraint("ck_activity_evaluations_accepted_weight_between_1_and_5", "\"accepted_weight\" BETWEEN 1 AND 5");
                    table.CheckConstraint("ck_activity_evaluations_confidence_between_0_and_1", "\"confidence\" IS NULL OR \"confidence\" BETWEEN 0 AND 1");
                    table.CheckConstraint("ck_activity_evaluations_requested_difficulty_between_1_and_5", "\"requested_difficulty\" BETWEEN 1 AND 5");
                    table.CheckConstraint("ck_activity_evaluations_requested_weight_between_1_and_5", "\"requested_weight\" BETWEEN 1 AND 5");
                    table.CheckConstraint("ck_activity_evaluations_xp_reward_between_1_and_100", "\"xp_reward_calculated\" BETWEEN 1 AND 100");
                    table.ForeignKey(
                        name: "fk_activity_evaluations_activities_activity_id",
                        column: x => x.activity_id,
                        principalTable: "activities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_activities_created_by_user_id",
                table: "activities",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_activities_group_id_status",
                table: "activities",
                columns: new[] { "group_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_activities_owner_user_id_status",
                table: "activities",
                columns: new[] { "owner_user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_activity_evaluations_activity_id_created_at",
                table: "activity_evaluations",
                columns: new[] { "activity_id", "created_at" },
                descending: new[] { false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            ArgumentNullException.ThrowIfNull(migrationBuilder);

            migrationBuilder.DropTable(
                name: "activity_evaluations");

            migrationBuilder.DropTable(
                name: "activities");
        }
    }
}
