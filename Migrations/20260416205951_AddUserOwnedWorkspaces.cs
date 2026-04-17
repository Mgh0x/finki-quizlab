using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudyForgeAI.Migrations
{
    /// <inheritdoc />
    public partial class AddUserOwnedWorkspaces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT OR IGNORE INTO "AppUsers" ("Id", "FullName", "Email", "PasswordHash", "CreatedAt", "LastLoginAt")
                VALUES ('00000000-0000-0000-0000-000000000000', 'Legacy Workspace', 'legacy-workspace@local', 'legacy-migration-only', CURRENT_TIMESTAMP, NULL);
                """);

            migrationBuilder.AddColumn<Guid>(
                name: "UserId",
                table: "QuizDocuments",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_QuizDocuments_UserId",
                table: "QuizDocuments",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_QuizDocuments_AppUsers_UserId",
                table: "QuizDocuments",
                column: "UserId",
                principalTable: "AppUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_QuizDocuments_AppUsers_UserId",
                table: "QuizDocuments");

            migrationBuilder.DropIndex(
                name: "IX_QuizDocuments_UserId",
                table: "QuizDocuments");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "QuizDocuments");

            migrationBuilder.DeleteData(
                table: "AppUsers",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000000"));
        }
    }
}
