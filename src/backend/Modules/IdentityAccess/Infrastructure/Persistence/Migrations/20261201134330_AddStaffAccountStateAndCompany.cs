using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransportPlatform.Modules.IdentityAccess.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStaffAccountStateAndCompany : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "company_id",
                schema: "identity_access",
                table: "users",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                schema: "identity_access",
                table: "users",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "must_change_password",
                schema: "identity_access",
                table: "users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""
                UPDATE identity_access.users AS users
                SET company_id = (
                    SELECT assignments.company_id
                    FROM identity_access.user_agency_assignments AS assignments
                    WHERE assignments."UserId" = users."Id"
                    ORDER BY assignments.company_id
                    LIMIT 1)
                WHERE users.role IN ('agency_admin', 'agent')
                  AND EXISTS (
                    SELECT 1
                    FROM identity_access.user_agency_assignments AS assignments
                    WHERE assignments."UserId" = users."Id");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "company_id",
                schema: "identity_access",
                table: "users");

            migrationBuilder.DropColumn(
                name: "is_active",
                schema: "identity_access",
                table: "users");

            migrationBuilder.DropColumn(
                name: "must_change_password",
                schema: "identity_access",
                table: "users");
        }
    }
}
