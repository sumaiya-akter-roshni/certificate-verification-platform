using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CertVerify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PublishDailyMerkleRoots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A table becomes append-only only when it is made. No code wrote to MerkleRoots before, so it is empty:
            // the check below stops the update instead of losing a row.
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM MerkleRoots) THROW 50010, 'MerkleRoots is not empty. Copy its rows before this update.', 1;");
            migrationBuilder.DropTable(name: "MerkleRoots");
            migrationBuilder.Sql(DatabaseScripts.CreateMerkleRoots);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The roots of an append-only table cannot be moved back, so going back loses them.
            migrationBuilder.DropTable(name: "MerkleRoots");
            migrationBuilder.CreateTable(
                name: "MerkleRoots",
                columns: table => new
                {
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    RootHash = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    FirstSequence = table.Column<long>(type: "bigint", nullable: false),
                    LastSequence = table.Column<long>(type: "bigint", nullable: false),
                    EntryCount = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table => table.PrimaryKey("PK_MerkleRoots", x => x.Day));
        }
    }
}
