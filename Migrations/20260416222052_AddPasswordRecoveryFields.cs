using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudyForgeAI.Migrations
{
    /// <inheritdoc />
    public partial class AddPasswordRecoveryFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PasswordResetTokenExpiresAt",
                table: "AppUsers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PasswordResetTokenHash",
                table: "AppUsers",
                type: "TEXT",
                maxLength: 128,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PasswordResetTokenExpiresAt",
                table: "AppUsers");

            migrationBuilder.DropColumn(
                name: "PasswordResetTokenHash",
                table: "AppUsers");
        }
    }
}
