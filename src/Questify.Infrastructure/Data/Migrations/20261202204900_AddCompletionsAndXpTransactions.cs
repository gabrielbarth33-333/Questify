using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable S138, CA1861

namespace Questify.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCompletionsAndXpTransactions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            ArgumentNullException.ThrowIfNull(migrationBuilder);

            migrationBuilder.CreateTable(
                name: "activity_completions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    activity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurrence_date = table.Column<DateOnly>(type: "date", nullable: false),
                    completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    completed_on_local_date = table.Column<DateOnly>(type: "date", nullable: false),
                    xp_awarded = table.Column<int>(type: "integer", nullable: false),
                    duration_minutes_snapshot = table.Column<int>(type: "integer", nullable: true),
                    category_snapshot = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_activity_completions", x => x.id);
                    table.CheckConstraint("ck_activity_completions_category", "\"category_snapshot\" IN ('None', 'Studies', 'Health', 'Work', 'Personal', 'Leisure', 'Other')");
                    table.CheckConstraint("ck_activity_completions_duration_snapshot_between_1_and_1440", "\"duration_minutes_snapshot\" IS NULL OR \"duration_minutes_snapshot\" BETWEEN 1 AND 1440");
                    table.CheckConstraint("ck_activity_completions_xp_awarded_non_negative", "\"xp_awarded\" >= 0");
                    table.ForeignKey(
                        name: "fk_activity_completions_activities_activity_id",
                        column: x => x.activity_id,
                        principalTable: "activities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_activity_completions_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "xp_transactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    amount = table.Column<int>(type: "integer", nullable: false),
                    source_completion_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_achievement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    occurred_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_xp_transactions", x => x.id);
                    table.CheckConstraint("ck_xp_transactions_amount_positive", "\"amount\" > 0");
                    table.CheckConstraint("ck_xp_transactions_type_source", "(\"type\" = 'ActivityCompletion' AND \"source_completion_id\" IS NOT NULL AND \"source_achievement_id\" IS NULL) OR (\"type\" = 'AchievementReward' AND \"source_achievement_id\" IS NOT NULL AND \"source_completion_id\" IS NULL)");
                    table.ForeignKey(
                        name: "fk_xp_transactions_activity_completions_source_completion_id",
                        column: x => x.source_completion_id,
                        principalTable: "activity_completions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_xp_transactions_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_activity_completions_activity_id_occurrence_date",
                table: "activity_completions",
                columns: new[] { "activity_id", "occurrence_date" });

            migrationBuilder.CreateIndex(
                name: "ix_activity_completions_activity_id_user_id_occurrence_date",
                table: "activity_completions",
                columns: new[] { "activity_id", "user_id", "occurrence_date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_activity_completions_user_id_completed_at",
                table: "activity_completions",
                columns: new[] { "user_id", "completed_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_activity_completions_user_id_completed_on_local_date",
                table: "activity_completions",
                columns: new[] { "user_id", "completed_on_local_date" });

            migrationBuilder.CreateIndex(
                name: "ix_xp_transactions_source_achievement_id",
                table: "xp_transactions",
                columns: new[] { "user_id", "source_achievement_id" },
                unique: true,
                filter: "\"source_achievement_id\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_xp_transactions_source_completion_id",
                table: "xp_transactions",
                column: "source_completion_id",
                unique: true,
                filter: "\"source_completion_id\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_xp_transactions_user_id_occurred_at",
                table: "xp_transactions",
                columns: new[] { "user_id", "occurred_at" },
                descending: new[] { false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            ArgumentNullException.ThrowIfNull(migrationBuilder);

            migrationBuilder.DropTable(
                name: "xp_transactions");

            migrationBuilder.DropTable(
                name: "activity_completions");
        }
    }
}
