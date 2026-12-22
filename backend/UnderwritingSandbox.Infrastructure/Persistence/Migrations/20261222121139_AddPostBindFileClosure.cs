using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UnderwritingSandbox.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPostBindFileClosure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CompletedAt",
                table: "PostBindTasks",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DocumentFileName",
                table: "PostBindTasks",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Rationale",
                table: "PostBindTasks",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FileClosedAt",
                table: "Policies",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PostBindTaskDocuments",
                columns: table => new
                {
                    TaskId = table.Column<int>(type: "integer", nullable: false),
                    Content = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PostBindTaskDocuments", x => x.TaskId);
                    table.ForeignKey(
                        name: "FK_PostBindTaskDocuments_PostBindTasks_TaskId",
                        column: x => x.TaskId,
                        principalTable: "PostBindTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PostBindTaskDocuments");

            migrationBuilder.DropColumn(
                name: "CompletedAt",
                table: "PostBindTasks");

            migrationBuilder.DropColumn(
                name: "DocumentFileName",
                table: "PostBindTasks");

            migrationBuilder.DropColumn(
                name: "Rationale",
                table: "PostBindTasks");

            migrationBuilder.DropColumn(
                name: "FileClosedAt",
                table: "Policies");
        }
    }
}
