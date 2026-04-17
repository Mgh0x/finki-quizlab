using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudyForgeAI.Models;
using StudyForgeAI.Services;
using StudyForgeAI.Services.AI;
using StudyForgeAI.ViewModels;

namespace StudyForgeAI.Controllers;

[Authorize]
public sealed class QuizController(
    IQuizRepositoryService quizRepositoryService,
    ICourseMaterialAnalysisService courseMaterialAnalysisService,
    IQuizGenerationService quizGenerationService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var quizSet = await quizRepositoryService.GetQuizSetAsync(id, cancellationToken);
        if (quizSet is null)
        {
            return NotFound();
        }

        return View(new QuizResultViewModel
        {
            QuizSet = quizSet,
            CourseProfile = courseMaterialAnalysisService.Analyze(quizSet.Document?.ExtractedText ?? string.Empty)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Print(Guid id, CancellationToken cancellationToken)
    {
        var quizSet = await quizRepositoryService.GetQuizSetAsync(id, cancellationToken);
        if (quizSet is null)
        {
            return NotFound();
        }

        return View(new QuizResultViewModel
        {
            QuizSet = quizSet,
            CourseProfile = courseMaterialAnalysisService.Analyze(quizSet.Document?.ExtractedText ?? string.Empty)
        });
    }

    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<IActionResult> Regenerate(Guid id, CancellationToken cancellationToken)
    {
        var existing = await quizRepositoryService.GetQuizSetAsync(id, cancellationToken);
        if (existing?.Document is null)
        {
            return NotFound();
        }

        var request = new QuizGenerationRequest
        {
            Title = $"{existing.Title} Refresh",
            CourseMode = "Auto",
            Difficulty = existing.Difficulty,
            QuestionType = existing.QuestionType,
            QuestionCount = existing.QuestionCount
        };

        var questions = await quizGenerationService.GenerateQuizAsync(existing.Document.ExtractedText, request, cancellationToken);
        var regenerated = await quizRepositoryService.SaveRegeneratedQuizSetAsync(existing.Document, request, questions, cancellationToken);

        TempData["ToastMessage"] = "A refreshed quiz set is ready.";
        TempData["ToastType"] = "success";
        return RedirectToAction(nameof(Details), new { id = regenerated.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Export(Guid id, string format = "txt", CancellationToken cancellationToken = default)
    {
        var quizSet = await quizRepositoryService.GetQuizSetAsync(id, cancellationToken);
        if (quizSet is null)
        {
            return NotFound();
        }

        var orderedQuestions = quizSet.Questions.OrderBy(x => x.QuestionText).ToList();

        if (string.Equals(format, "json", StringComparison.OrdinalIgnoreCase))
        {
            return File(
                Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
                {
                    quizSet.Id,
                    quizSet.Title,
                    SourceFile = quizSet.Document?.FileName,
                    quizSet.Difficulty,
                    quizSet.QuestionType,
                    quizSet.CreatedAt,
                    Questions = orderedQuestions.Select(question => new
                    {
                        question.QuestionText,
                        question.Type,
                        question.Difficulty,
                        question.OptionA,
                        question.OptionB,
                        question.OptionC,
                        question.OptionD,
                        question.CorrectAnswer,
                        question.Explanation
                    })
                }, new JsonSerializerOptions { WriteIndented = true })),
                "application/json",
                $"{SanitizeFileName(quizSet.Title)}-quiz.json");
        }

        if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
        {
            var csv = new StringBuilder();
            csv.AppendLine("QuestionText,Type,Difficulty,OptionA,OptionB,OptionC,OptionD,CorrectAnswer,Explanation");

            foreach (var question in orderedQuestions)
            {
                csv.AppendLine(string.Join(",",
                    EscapeCsv(question.QuestionText),
                    EscapeCsv(question.Type),
                    EscapeCsv(question.Difficulty),
                    EscapeCsv(question.OptionA),
                    EscapeCsv(question.OptionB),
                    EscapeCsv(question.OptionC),
                    EscapeCsv(question.OptionD),
                    EscapeCsv(question.CorrectAnswer),
                    EscapeCsv(question.Explanation)));
            }

            return File(
                Encoding.UTF8.GetBytes(csv.ToString()),
                "text/csv",
                $"{SanitizeFileName(quizSet.Title)}-quiz.csv");
        }

        var builder = new StringBuilder();
        builder.AppendLine(quizSet.Title);
        builder.AppendLine($"Source: {quizSet.Document?.FileName}");
        builder.AppendLine($"Difficulty: {quizSet.Difficulty}");
        builder.AppendLine($"Type: {quizSet.QuestionType}");
        builder.AppendLine();

        for (var index = 0; index < orderedQuestions.Count; index++)
        {
            var question = orderedQuestions[index];
            builder.AppendLine($"{index + 1}. {question.QuestionText}");
            if (!string.IsNullOrWhiteSpace(question.OptionA)) builder.AppendLine($"A. {question.OptionA}");
            if (!string.IsNullOrWhiteSpace(question.OptionB)) builder.AppendLine($"B. {question.OptionB}");
            if (!string.IsNullOrWhiteSpace(question.OptionC)) builder.AppendLine($"C. {question.OptionC}");
            if (!string.IsNullOrWhiteSpace(question.OptionD)) builder.AppendLine($"D. {question.OptionD}");
            builder.AppendLine($"Correct Answer: {question.CorrectAnswer}");
            builder.AppendLine($"Explanation: {question.Explanation}");
            builder.AppendLine();
        }

        return File(
            Encoding.UTF8.GetBytes(builder.ToString()),
            "text/plain",
            $"{SanitizeFileName(quizSet.Title)}-quiz.txt");
    }

    private static string SanitizeFileName(string input)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Join(string.Empty, input.Select(ch => invalid.Contains(ch) ? '-' : ch)).Trim();
    }

    private static string EscapeCsv(string? value)
    {
        var safeValue = value?.Replace("\"", "\"\"", StringComparison.Ordinal) ?? string.Empty;
        return $"\"{safeValue}\"";
    }
}
