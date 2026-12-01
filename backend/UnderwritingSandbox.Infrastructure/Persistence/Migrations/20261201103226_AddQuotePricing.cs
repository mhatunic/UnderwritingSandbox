using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UnderwritingSandbox.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddQuotePricing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "BenchmarkPrice",
                table: "Quotes",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TechnicalPrice",
                table: "Quotes",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BenchmarkPrice",
                table: "Quotes");

            migrationBuilder.DropColumn(
                name: "TechnicalPrice",
                table: "Quotes");
        }
    }
}
