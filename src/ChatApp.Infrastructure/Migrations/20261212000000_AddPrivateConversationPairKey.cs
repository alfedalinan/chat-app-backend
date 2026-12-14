using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChatApp.Infrastructure.Migrations;

public partial class AddPrivateConversationPairKey : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "PrivatePairKey",
            table: "Conversations",
            type: "character varying(65)",
            maxLength: 65,
            nullable: true);

        // Preserve the identity of private conversations that already exist.
        migrationBuilder.Sql(@"
            UPDATE \"Conversations\" AS c
            SET \"PrivatePairKey\" = pairs.\"PairKey\"
            FROM (
                SELECT \"ConversationId\",
                       string_agg(replace(\"UserId\"::text, '-', ''), ':' ORDER BY \"UserId\") AS \"PairKey\"
                FROM \"ConversationParticipants\"
                GROUP BY \"ConversationId\"
                HAVING count(*) = 2
            ) AS pairs
            WHERE c.\"Id\" = pairs.\"ConversationId\" AND c.\"IsGroup\" = FALSE;");

        migrationBuilder.CreateIndex(
            name: "IX_Conversations_PrivatePairKey",
            table: "Conversations",
            column: "PrivatePairKey",
            unique: true,
            filter: "\"IsGroup\" = FALSE AND \"PrivatePairKey\" IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Conversations_PrivatePairKey",
            table: "Conversations");

        migrationBuilder.DropColumn(
            name: "PrivatePairKey",
            table: "Conversations");
    }
}
