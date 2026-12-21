using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CertVerify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UseTwoFactorCodesOnce : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "LastTwoFactorStep",
                table: "AspNetUsers",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastTwoFactorStep",
                table: "AspNetUsers");
        }
    }
}
