using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CertVerify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ApproveWholeBatches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BatchApprovals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BulkUploadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApproverId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<short>(type: "smallint", nullable: false),
                    TotalRows = table.Column<int>(type: "int", nullable: false),
                    ApprovedRows = table.Column<int>(type: "int", nullable: false),
                    SkippedRows = table.Column<int>(type: "int", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BatchApprovals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BatchApprovals_AspNetUsers_ApproverId",
                        column: x => x.ApproverId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BatchApprovals_BulkUploads_BulkUploadId",
                        column: x => x.BulkUploadId,
                        principalTable: "BulkUploads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BatchApprovals_ApproverId",
                table: "BatchApprovals",
                column: "ApproverId");

            migrationBuilder.CreateIndex(
                name: "IX_BatchApprovals_BulkUploadId_StartedAt",
                table: "BatchApprovals",
                columns: new[] { "BulkUploadId", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BatchApprovals_OneRunning",
                table: "BatchApprovals",
                column: "BulkUploadId",
                unique: true,
                filter: "[Status] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BatchApprovals");
        }
    }
}
