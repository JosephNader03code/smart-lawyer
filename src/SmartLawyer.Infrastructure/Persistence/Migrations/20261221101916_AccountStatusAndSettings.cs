using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartLawyer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AccountStatusAndSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "email",
                schema: "app",
                table: "memberships",
                type: "character varying(320)",
                maxLength: 320,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "status",
                schema: "app",
                table: "memberships",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Active");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "status_changed_at",
                schema: "app",
                table: "memberships",
                type: "timestamp with time zone",
                nullable: true);

            // نقل الإيميل للحسابات الموجودة. جدول users عليه FORCE ROW LEVEL SECURITY، فبنفكه لحظياً عشان صاحب الجداول يقرا.
            migrationBuilder.Sql("""
                ALTER TABLE app.users NO FORCE ROW LEVEL SECURITY;
                UPDATE app.memberships m SET email = u.email FROM app.users u WHERE u.id = m.user_id;
                ALTER TABLE app.users FORCE ROW LEVEL SECURITY;
                """);

            migrationBuilder.CreateTable(
                name: "platform_settings",
                schema: "app",
                columns: table => new
                {
                    key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    value = table.Column<string>(type: "text", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_platform_settings", x => x.key);
                });

            migrationBuilder.CreateIndex(
                name: "ix_memberships_status",
                schema: "app",
                table: "memberships",
                column: "status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "platform_settings",
                schema: "app");

            migrationBuilder.DropIndex(
                name: "ix_memberships_status",
                schema: "app",
                table: "memberships");

            migrationBuilder.DropColumn(
                name: "email",
                schema: "app",
                table: "memberships");

            migrationBuilder.DropColumn(
                name: "status",
                schema: "app",
                table: "memberships");

            migrationBuilder.DropColumn(
                name: "status_changed_at",
                schema: "app",
                table: "memberships");
        }
    }
}
