using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TransportPlatform.Modules.IdentityAccess.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PassengerProfileFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "normalized_dni",
                schema: "identity_access",
                table: "users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(8)",
                oldMaxLength: 8,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "document_type",
                schema: "identity_access",
                table: "users",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "first_names",
                schema: "identity_access",
                table: "users",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "last_names",
                schema: "identity_access",
                table: "users",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE identity_access.users
                SET first_names = CASE
                        WHEN position(' ' in btrim(full_name)) = 0 THEN btrim(full_name)
                        ELSE regexp_replace(btrim(full_name), '\s+\S+$', '')
                    END,
                    last_names = CASE
                        WHEN position(' ' in btrim(full_name)) = 0 THEN ''
                        ELSE substring(btrim(full_name) from '\S+$')
                    END,
                    document_type = CASE WHEN normalized_dni IS NULL THEN NULL ELSE 'Dni' END;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "first_names",
                schema: "identity_access",
                table: "users",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "last_names",
                schema: "identity_access",
                table: "users",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "document_type",
                schema: "identity_access",
                table: "users");

            migrationBuilder.DropColumn(
                name: "first_names",
                schema: "identity_access",
                table: "users");

            migrationBuilder.DropColumn(
                name: "last_names",
                schema: "identity_access",
                table: "users");

            migrationBuilder.AlterColumn<string>(
                name: "normalized_dni",
                schema: "identity_access",
                table: "users",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldNullable: true);
        }
    }
}
