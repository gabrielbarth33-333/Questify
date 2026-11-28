using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Questify.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class FixUserIdentityAndProgressDefaults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            ArgumentNullException.ThrowIfNull(migrationBuilder);
            DropCreatedAtColumn(migrationBuilder);
            ApplyDefaults(migrationBuilder);
            AddLowercaseConstraints(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            ArgumentNullException.ThrowIfNull(migrationBuilder);
            DropLowercaseConstraints(migrationBuilder);
            RemoveDefaults(migrationBuilder);
            AddCreatedAtColumn(migrationBuilder);
        }

        private static void DropCreatedAtColumn(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "created_at", table: "user_progress");
        }

        private static void ApplyDefaults(MigrationBuilder migrationBuilder)
        {
            ApplyUserDefaults(migrationBuilder);
            ApplyUserProgressDefaults(migrationBuilder);
        }

        private static void ApplyUserDefaults(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "time_zone_id",
                table: "users",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "America/Sao_Paulo",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64);
        }

        private static void ApplyUserProgressDefaults(MigrationBuilder migrationBuilder)
        {
            ApplyUserProgressXpAndLongestDefaults(migrationBuilder);
            ApplyUserProgressLevelAndCurrentDefaults(migrationBuilder);
        }

        private static void ApplyUserProgressXpAndLongestDefaults(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<long>(
                name: "total_xp",
                table: "user_progress",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AlterColumn<int>(
                name: "longest_streak",
                table: "user_progress",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer");
        }

        private static void ApplyUserProgressLevelAndCurrentDefaults(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "level",
                table: "user_progress",
                type: "integer",
                nullable: false,
                defaultValue: 1,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AlterColumn<int>(
                name: "current_streak",
                table: "user_progress",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer");
        }

        private static void AddLowercaseConstraints(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "ck_users_email_lowercase",
                table: "users",
                sql: "\"email\" = lower(\"email\")");

            migrationBuilder.AddCheckConstraint(
                name: "ck_users_username_lowercase",
                table: "users",
                sql: "\"username\" = lower(\"username\")");
        }

        private static void DropLowercaseConstraints(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(name: "ck_users_email_lowercase", table: "users");
            migrationBuilder.DropCheckConstraint(name: "ck_users_username_lowercase", table: "users");
        }

        private static void RemoveDefaults(MigrationBuilder migrationBuilder)
        {
            RemoveUserDefaults(migrationBuilder);
            RemoveUserProgressDefaults(migrationBuilder);
        }

        private static void RemoveUserDefaults(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "time_zone_id",
                table: "users",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldDefaultValue: "America/Sao_Paulo");
        }

        private static void RemoveUserProgressDefaults(MigrationBuilder migrationBuilder)
        {
            RemoveUserProgressXpAndLongestDefaults(migrationBuilder);
            RemoveUserProgressLevelAndCurrentDefaults(migrationBuilder);
        }

        private static void RemoveUserProgressXpAndLongestDefaults(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<long>(
                name: "total_xp",
                table: "user_progress",
                type: "bigint",
                nullable: false,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldDefaultValue: 0L);

            migrationBuilder.AlterColumn<int>(
                name: "longest_streak",
                table: "user_progress",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldDefaultValue: 0);
        }

        private static void RemoveUserProgressLevelAndCurrentDefaults(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "level",
                table: "user_progress",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldDefaultValue: 1);

            migrationBuilder.AlterColumn<int>(
                name: "current_streak",
                table: "user_progress",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldDefaultValue: 0);
        }

        private static void AddCreatedAtColumn(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "user_progress",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));
        }
    }
}
