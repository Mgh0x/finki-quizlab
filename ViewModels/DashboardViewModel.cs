using StudyForgeAI.Models;

namespace StudyForgeAI.ViewModels;

public sealed class DashboardViewModel
{
    public bool IsAuthenticated { get; init; }

    public string WorkspaceLabel { get; init; } = "your workspace";

    public int TotalDocuments { get; init; }

    public int TotalQuizSets { get; init; }

    public int TotalQuestions { get; init; }

    public double AverageQuestionsPerQuiz { get; init; }

    public DateTime? LatestQuizCreatedAt { get; init; }

    public IReadOnlyCollection<DashboardHighlightViewModel> Highlights { get; init; } = [];

    public IReadOnlyCollection<DashboardSourceViewModel> TopSources { get; init; } = [];

    public IReadOnlyCollection<QuizSummaryViewModel> RecentQuizSets { get; init; } = [];
}

public sealed class DashboardHighlightViewModel
{
    public string Label { get; init; } = string.Empty;

    public string Value { get; init; } = string.Empty;

    public string SupportingText { get; init; } = string.Empty;
}

public sealed class DashboardSourceViewModel
{
    public string FileName { get; init; } = string.Empty;

    public int QuizSetCount { get; init; }

    public int QuestionCount { get; init; }
}

public sealed class QuizSummaryViewModel
{
    public Guid Id { get; init; }

    public string Title { get; init; } = string.Empty;

    public string FileName { get; init; } = string.Empty;

    public string Difficulty { get; init; } = string.Empty;

    public string QuestionType { get; init; } = string.Empty;

    public int QuestionCount { get; init; }

    public DateTime CreatedAt { get; init; }

    public static QuizSummaryViewModel FromEntity(QuizSet entity)
    {
        return new QuizSummaryViewModel
        {
            Id = entity.Id,
            Title = entity.Title,
            FileName = entity.Document?.FileName ?? "Unknown file",
            Difficulty = entity.Difficulty,
            QuestionType = entity.QuestionType,
            QuestionCount = entity.Questions.Count,
            CreatedAt = entity.CreatedAt
        };
    }
}
