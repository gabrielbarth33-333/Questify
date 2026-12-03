using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Questify.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveGroupMemberSoftDeleteFinal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            ArgumentNullException.ThrowIfNull(migrationBuilder);

            migrationBuilder.DropColumn(
                name: "removed_at",
                table: "group_members");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            ArgumentNullException.ThrowIfNull(migrationBuilder);

            migrationBuilder.AddColumn<DateTime>(
                name: "removed_at",
                table: "group_members",
                type: "timestamp with time zone",
                nullable: true);
        }
    }
}
