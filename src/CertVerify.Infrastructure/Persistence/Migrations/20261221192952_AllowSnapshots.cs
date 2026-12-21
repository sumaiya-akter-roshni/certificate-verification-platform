using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CertVerify.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AllowSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(DatabaseScripts.AllowSnapshots, suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Snapshots stay allowed: they do no harm without this program.
        }
    }
}
