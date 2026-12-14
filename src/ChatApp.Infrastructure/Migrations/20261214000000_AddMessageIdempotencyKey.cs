using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChatApp.Infrastructure.Migrations;

public partial class _20261214000000_AddMessageIdempotencyKey : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "IdempotencyKey",
            table: "Messages",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.Sql("UPDATE \"Messages\" SET \"IdempotencyKey\" = \"Id\"::text WHERE \"IdempotencyKey\" IS NULL;");

        migrationBuilder.AlterColumn<string>(
            name: "IdempotencyKey",
            table: "Messages",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(100)",
            oldMaxLength: 100,
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Messages_SenderId_IdempotencyKey",
            table: "Messages",
            columns: new[] { "SenderId", "IdempotencyKey" },
            unique: true,
            filter: "\"IdempotencyKey\" IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Messages_SenderId_IdempotencyKey",
            table: "Messages");

        migrationBuilder.DropColumn(
            name: "IdempotencyKey",
            table: "Messages");
    }
}
