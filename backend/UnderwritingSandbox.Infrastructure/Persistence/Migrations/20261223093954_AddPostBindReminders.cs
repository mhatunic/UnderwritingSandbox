using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace UnderwritingSandbox.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPostBindReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PostBindReminders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PostBindTaskId = table.Column<int>(type: "integer", nullable: false),
                    ReminderDay = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PostBindReminders", x => x.Id);
                    table.CheckConstraint("CK_PostBindReminders_ReminderDay", "\"ReminderDay\" IN (14, 21)");
                    table.ForeignKey(
                        name: "FK_PostBindReminders_PostBindTasks_PostBindTaskId",
                        column: x => x.PostBindTaskId,
                        principalTable: "PostBindTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PostBindReminders_PostBindTaskId_ReminderDay",
                table: "PostBindReminders",
                columns: new[] { "PostBindTaskId", "ReminderDay" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PostBindReminders");
        }
    }
}
