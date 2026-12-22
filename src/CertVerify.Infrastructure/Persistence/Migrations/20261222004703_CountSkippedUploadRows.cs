using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CertVerify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CountSkippedUploadRows : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SkippedRows",
                table: "BulkUploads",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SkippedRows",
                table: "BulkUploads");
        }
    }
}
