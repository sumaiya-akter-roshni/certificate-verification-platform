using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CertVerify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class KeepCheckedUploadRows : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BulkUploadRowErrors_BulkUploadId",
                table: "BulkUploadRowErrors");

            migrationBuilder.DropColumn(
                name: "StoragePath",
                table: "BulkUploads");

            migrationBuilder.CreateTable(
                name: "BulkUploadRows",
                columns: table => new
                {
                    BulkUploadId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowNumber = table.Column<int>(type: "int", nullable: false),
                    ExamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InstitutionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RollNo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RegistrationNo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    StudentGroup = table.Column<short>(type: "smallint", nullable: false),
                    Gpa = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: false),
                    StudentName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    FatherName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    MotherName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DateOfBirth = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BulkUploadRows", x => new { x.BulkUploadId, x.RowNumber });
                    table.CheckConstraint("CK_BulkUploadRows_GpaRange", "[Gpa] BETWEEN 0 AND 5");
                    table.ForeignKey(
                        name: "FK_BulkUploadRows_BulkUploads_BulkUploadId",
                        column: x => x.BulkUploadId,
                        principalTable: "BulkUploads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BulkUploadRows_Exams_ExamId",
                        column: x => x.ExamId,
                        principalTable: "Exams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BulkUploadRows_Institutions_InstitutionId",
                        column: x => x.InstitutionId,
                        principalTable: "Institutions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BulkUploadRowErrors_BulkUploadId_RowNumber",
                table: "BulkUploadRowErrors",
                columns: new[] { "BulkUploadId", "RowNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_BulkUploadRows_ExamId",
                table: "BulkUploadRows",
                column: "ExamId");

            migrationBuilder.CreateIndex(
                name: "IX_BulkUploadRows_InstitutionId",
                table: "BulkUploadRows",
                column: "InstitutionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BulkUploadRows");

            migrationBuilder.DropIndex(
                name: "IX_BulkUploadRowErrors_BulkUploadId_RowNumber",
                table: "BulkUploadRowErrors");

            migrationBuilder.AddColumn<string>(
                name: "StoragePath",
                table: "BulkUploads",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_BulkUploadRowErrors_BulkUploadId",
                table: "BulkUploadRowErrors",
                column: "BulkUploadId");
        }
    }
}
