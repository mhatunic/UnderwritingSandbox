using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UnderwritingSandbox.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddQuoteRateChangeOverride : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RateChangeOverrideComment",
                table: "Quotes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RateChangeOverridePercent",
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
                name: "RateChangeOverrideComment",
                table: "Quotes");

            migrationBuilder.DropColumn(
                name: "RateChangeOverridePercent",
                table: "Quotes");
        }
    }
}
