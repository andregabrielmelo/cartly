using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cartly.Infrastructure.Data.Migrations;

/// <summary>
/// Moves an invitation's list out of its row into <c>shopping_list_invitations</c> (ADR 045).
/// Written by hand: EF scaffolds the renamed entity as a dropped and a created table, which would
/// lose the open invitations. The previous release can't use invitations on this schema; revert
/// this migration before rolling back to it.
/// </summary>
public partial class _20261217012141_SplitInvitationsFromLists : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameTable(name: "list_invitations", newName: "invitations");
        migrationBuilder.Sql(
            "ALTER TABLE invitations RENAME CONSTRAINT pk_list_invitations TO pk_invitations;"
        );
        migrationBuilder.RenameIndex(
            name: "ix_list_invitations_token_hash",
            table: "invitations",
            newName: "ix_invitations_token_hash"
        );

        migrationBuilder.CreateTable(
            name: "shopping_list_invitations",
            columns: table => new
            {
                shopping_list_id = table.Column<Guid>(type: "uuid", nullable: false),
                invitation_id = table.Column<Guid>(type: "uuid", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_shopping_list_invitations", x => new
                {
                    x.shopping_list_id,
                    x.invitation_id,
                });
                table.ForeignKey(
                    name: "fk_shopping_list_invitations_invitations_invitation_id",
                    column: x => x.invitation_id,
                    principalTable: "invitations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
                table.ForeignKey(
                    name: "fk_shopping_list_invitations_shopping_lists_shopping_list_id",
                    column: x => x.shopping_list_id,
                    principalTable: "shopping_lists",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade
                );
            }
        );
        migrationBuilder.CreateIndex(
            name: "ix_shopping_list_invitations_invitation_id",
            table: "shopping_list_invitations",
            column: "invitation_id",
            unique: true
        );

        migrationBuilder.Sql(
            """
            INSERT INTO shopping_list_invitations (shopping_list_id, invitation_id)
            SELECT shopping_list_id, id FROM invitations;
            """
        );

        migrationBuilder.DropForeignKey(
            name: "fk_list_invitations_shopping_lists_shopping_list_id",
            table: "invitations"
        );
        migrationBuilder.DropIndex(
            name: "ix_list_invitations_shopping_list_id",
            table: "invitations"
        );
        migrationBuilder.DropColumn(name: "shopping_list_id", table: "invitations");
        RenameNotNullConstraints(
            migrationBuilder,
            "invitations",
            "list_invitations",
            "invitations"
        );

        // Every inviter still exists: only a list's owner invites, and deleting them deleted the
        // list and its invitations.
        migrationBuilder.CreateIndex(
            name: "ix_invitations_invited_by",
            table: "invitations",
            column: "invited_by"
        );
        migrationBuilder.AddForeignKey(
            name: "fk_invitations_users_invited_by",
            table: "invitations",
            column: "invited_by",
            principalTable: "users",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade
        );
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_invitations_users_invited_by",
            table: "invitations"
        );
        migrationBuilder.DropIndex(name: "ix_invitations_invited_by", table: "invitations");

        // Nullable until it's filled; an invitation without a list opens nothing.
        migrationBuilder.AddColumn<Guid>(
            name: "shopping_list_id",
            table: "invitations",
            type: "uuid",
            nullable: true
        );
        migrationBuilder.Sql(
            """
            UPDATE invitations
            SET shopping_list_id = link.shopping_list_id
            FROM shopping_list_invitations AS link
            WHERE link.invitation_id = invitations.id;

            DELETE FROM invitations WHERE shopping_list_id IS NULL;
            """
        );
        migrationBuilder.AlterColumn<Guid>(
            name: "shopping_list_id",
            table: "invitations",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true
        );
        migrationBuilder.DropTable(name: "shopping_list_invitations");

        migrationBuilder.RenameIndex(
            name: "ix_invitations_token_hash",
            table: "invitations",
            newName: "ix_list_invitations_token_hash"
        );
        migrationBuilder.Sql(
            "ALTER TABLE invitations RENAME CONSTRAINT pk_invitations TO pk_list_invitations;"
        );
        migrationBuilder.RenameTable(name: "invitations", newName: "list_invitations");
        RenameNotNullConstraints(
            migrationBuilder,
            "list_invitations",
            "invitations",
            "list_invitations"
        );
        migrationBuilder.CreateIndex(
            name: "ix_list_invitations_shopping_list_id",
            table: "list_invitations",
            column: "shopping_list_id"
        );
        migrationBuilder.AddForeignKey(
            name: "fk_list_invitations_shopping_lists_shopping_list_id",
            table: "list_invitations",
            column: "shopping_list_id",
            principalTable: "shopping_lists",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade
        );
    }

    /// <summary>
    /// Postgres 18 names each NOT NULL constraint after its table (<c>list_invitations_uses_not_null</c>)
    /// and keeps the name when the table is renamed. Earlier versions have none, so this finds them.
    /// </summary>
    private static void RenameNotNullConstraints(
        MigrationBuilder migrationBuilder,
        string table,
        string from,
        string to
    ) =>
        migrationBuilder.Sql(
            $"""
            DO $$
            DECLARE name text;
            BEGIN
                FOR name IN
                    SELECT conname FROM pg_constraint
                    WHERE conrelid = '{table}'::regclass AND contype = 'n'
                        AND starts_with(conname, '{from}_')
                LOOP
                    EXECUTE format(
                        'ALTER TABLE {table} RENAME CONSTRAINT %I TO %I',
                        name,
                        '{to}' || substr(name, length('{from}') + 1)
                    );
                END LOOP;
            END $$;
            """
        );
}
