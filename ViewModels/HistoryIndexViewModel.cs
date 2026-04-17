using StudyForgeAI.Models;

namespace StudyForgeAI.ViewModels;

public sealed class HistoryIndexViewModel
{
    public IReadOnlyCollection<QuizSet> QuizSets { get; init; } = [];

    public string SearchTerm { get; init; } = string.Empty;

    public string Difficulty { get; init; } = "All";

    public string QuestionType { get; init; } = "All";

    public string SortBy { get; init; } = "Newest";

    public IReadOnlyCollection<string> DifficultyOptions { get; init; } = ["All", "Beginner", "Intermediate", "Advanced"];

    public IReadOnlyCollection<string> QuestionTypeOptions { get; init; } = ["All", "Multiple Choice"];

    public IReadOnlyCollection<string> SortOptions { get; init; } = ["Newest", "Oldest", "Most Questions", "Title"];

    public int TotalQuestions { get; init; }

    public double AverageQuestionsPerQuiz { get; init; }

    public string MostCommonDifficulty { get; init; } = "N/A";
}
