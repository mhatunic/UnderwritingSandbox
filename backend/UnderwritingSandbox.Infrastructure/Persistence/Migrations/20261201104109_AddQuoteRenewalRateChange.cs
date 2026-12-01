using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UnderwritingSandbox.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddQuoteRenewalRateChange : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ExpiringPremium",
                table: "Quotes",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsRenewal",
                table: "Quotes",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RateChangePercent",
                table: "Quotes",
                type: "numeric(22,2)",
                precision: 22,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExpiringPremium",
                table: "Quotes");

            migrationBuilder.DropColumn(
                name: "IsRenewal",
                table: "Quotes");

            migrationBuilder.DropColumn(
                name: "RateChangePercent",
                table: "Quotes");
        }
    }
}
