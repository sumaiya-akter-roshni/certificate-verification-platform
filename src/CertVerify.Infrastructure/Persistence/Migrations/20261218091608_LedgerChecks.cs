using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CertVerify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LedgerChecks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LedgerChecks",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EntriesChecked = table.Column<long>(type: "bigint", nullable: false),
                    LastEntryHash = table.Column<byte[]>(type: "bytea", nullable: true),
                    BrokenSequence = table.Column<long>(type: "bigint", nullable: true),
                    Problem = table.Column<short>(type: "smallint", nullable: true),
                    CheckedById = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LedgerChecks", x => x.Id);
                    table.CheckConstraint("CK_LedgerChecks_Problem", "(\"Problem\" IS NULL) = (\"BrokenSequence\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_LedgerChecks_AspNetUsers_CheckedById",
                        column: x => x.CheckedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LedgerChecks_CheckedById",
                table: "LedgerChecks",
                column: "CheckedById");

            migrationBuilder.Sql(DatabaseScripts.CreateLedgerCheckGuard);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(DatabaseScripts.DropLedgerCheckGuard);

            migrationBuilder.DropTable(
                name: "LedgerChecks");
        }
    }
}
