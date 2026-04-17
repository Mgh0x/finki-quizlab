using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudyForgeAI.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "QuizDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    FileName = table.Column<string>(type: "TEXT", maxLength: 260, nullable: false),
                    StoredFilePath = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                    ExtractedText = table.Column<string>(type: "TEXT", nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuizDocuments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "QuizSets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    DocumentId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Difficulty = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    QuestionType = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    QuestionCount = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuizSets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QuizSets_QuizDocuments_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "QuizDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "QuizQuestions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    QuizSetId = table.Column<Guid>(type: "TEXT", nullable: false),
                    QuestionText = table.Column<string>(type: "TEXT", nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Difficulty = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    OptionA = table.Column<string>(type: "TEXT", maxLength: 400, nullable: true),
                    OptionB = table.Column<string>(type: "TEXT", maxLength: 400, nullable: true),
                    OptionC = table.Column<string>(type: "TEXT", maxLength: 400, nullable: true),
                    OptionD = table.Column<string>(type: "TEXT", maxLength: 400, nullable: true),
                    CorrectAnswer = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    Explanation = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuizQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QuizQuestions_QuizSets_QuizSetId",
                        column: x => x.QuizSetId,
                        principalTable: "QuizSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QuizQuestions_QuizSetId",
                table: "QuizQuestions",
                column: "QuizSetId");

            migrationBuilder.CreateIndex(
                name: "IX_QuizSets_DocumentId",
                table: "QuizSets",
                column: "DocumentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QuizQuestions");

            migrationBuilder.DropTable(
                name: "QuizSets");

            migrationBuilder.DropTable(
                name: "QuizDocuments");
        }
    }
}
