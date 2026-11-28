using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Questify.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class CreateUsersAndProgress : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            ArgumentNullException.ThrowIfNull(migrationBuilder);
            CreateUsersTable(migrationBuilder);
            CreateUserProgressTable(migrationBuilder);
            CreateUsersIndexes(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            ArgumentNullException.ThrowIfNull(migrationBuilder);

            migrationBuilder.DropTable(name: "user_progress");
            migrationBuilder.DropTable(name: "users");
        }

        private static void CreateUsersTable(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    username = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    display_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    password_hash = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    time_zone_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                    table.CheckConstraint("ck_users_username_format", "\"username\" ~ '^[a-z0-9_.]{3,30}$'");
                });
        }

        private static void CreateUserProgressTable(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "user_progress",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    total_xp = table.Column<long>(type: "bigint", nullable: false),
                    level = table.Column<int>(type: "integer", nullable: false),
                    current_streak = table.Column<int>(type: "integer", nullable: false),
                    longest_streak = table.Column<int>(type: "integer", nullable: false),
                    last_active_date = table.Column<DateOnly>(type: "date", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_progress", x => x.user_id);
                    table.CheckConstraint("ck_user_progress_current_streak_non_negative", "\"current_streak\" >= 0");
                    table.CheckConstraint("ck_user_progress_level_between_1_and_100", "\"level\" BETWEEN 1 AND 100");
                    table.CheckConstraint("ck_user_progress_longest_streak_greater_or_equal_current", "\"longest_streak\" >= \"current_streak\"");
                    table.CheckConstraint("ck_user_progress_total_xp_non_negative", "\"total_xp\" >= 0");
                    table.ForeignKey(
                        name: "fk_user_progress_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        private static void CreateUsersIndexes(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_users_email",
                table: "users",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_users_username",
                table: "users",
                column: "username",
                unique: true);
        }
    }
}
