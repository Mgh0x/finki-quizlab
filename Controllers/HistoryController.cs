using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudyForgeAI.Services;
using StudyForgeAI.ViewModels;

namespace StudyForgeAI.Controllers;

[Authorize]
public sealed class HistoryController(IQuizRepositoryService quizRepositoryService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(
        string? searchTerm,
        string difficulty = "All",
        string questionType = "All",
        string sortBy = "Newest",
        CancellationToken cancellationToken = default)
    {
        var quizSets = await quizRepositoryService.GetQuizHistoryAsync(cancellationToken);

        var filtered = quizSets
            .Where(set => string.IsNullOrWhiteSpace(searchTerm)
                || set.Title.Contains(searchTerm, StringComparison.OrdinalIgnoreCase)
                || (set.Document?.FileName?.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ?? false))
            .Where(set => string.Equals(difficulty, "All", StringComparison.OrdinalIgnoreCase)
                || string.Equals(set.Difficulty, difficulty, StringComparison.OrdinalIgnoreCase))
            .Where(set => string.Equals(questionType, "All", StringComparison.OrdinalIgnoreCase)
                || string.Equals(set.QuestionType, questionType, StringComparison.OrdinalIgnoreCase))
            .ToList();

        filtered = sortBy switch
        {
            "Oldest" => filtered.OrderBy(set => set.CreatedAt).ToList(),
            "Most Questions" => filtered.OrderByDescending(set => set.Questions.Count).ThenByDescending(set => set.CreatedAt).ToList(),
            "Title" => filtered.OrderBy(set => set.Title).ThenByDescending(set => set.CreatedAt).ToList(),
            _ => filtered.OrderByDescending(set => set.CreatedAt).ToList()
        };

        return View(new HistoryIndexViewModel
        {
            QuizSets = filtered,
            SearchTerm = searchTerm?.Trim() ?? string.Empty,
            Difficulty = difficulty,
            QuestionType = questionType,
            SortBy = sortBy,
            TotalQuestions = filtered.Sum(set => set.Questions.Count),
            AverageQuestionsPerQuiz = filtered.Count == 0 ? 0 : Math.Round(filtered.Average(set => set.Questions.Count), 1),
            MostCommonDifficulty = filtered.Count == 0
                ? "N/A"
                : filtered.GroupBy(set => set.Difficulty)
                    .OrderByDescending(group => group.Count())
                    .ThenBy(group => group.Key)
                    .Select(group => group.Key)
                    .First()
        });
    }

    [HttpGet]
    public IActionResult Details(Guid id)
    {
        return RedirectToAction("Details", "Quiz", new { id });
    }
}
