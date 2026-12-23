using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UnderwritingSandbox.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUnderwritingOutboxTraceContext : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TraceParent",
                table: "UnderwritingOutboxMessages",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TraceState",
                table: "UnderwritingOutboxMessages",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TraceParent",
                table: "UnderwritingOutboxMessages");

            migrationBuilder.DropColumn(
                name: "TraceState",
                table: "UnderwritingOutboxMessages");
        }
    }
}
