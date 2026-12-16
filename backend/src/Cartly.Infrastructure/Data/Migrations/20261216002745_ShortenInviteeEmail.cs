using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cartly.Infrastructure.Data.Migrations;

/// <inheritdoc />
public partial class _20261216002745_ShortenInviteeEmail : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "invitee_email",
            table: "list_invitations",
            type: "character varying(254)",
            maxLength: 254,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(320)",
            oldMaxLength: 320,
            oldNullable: true
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "invitee_email",
            table: "list_invitations",
            type: "character varying(320)",
            maxLength: 320,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(254)",
            oldMaxLength: 254,
            oldNullable: true
        );
    }
}
