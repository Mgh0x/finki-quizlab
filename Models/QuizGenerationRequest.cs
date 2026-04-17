namespace StudyForgeAI.Models;

public sealed class QuizGenerationRequest
{
    public string Title { get; init; } = string.Empty;

    public string CourseMode { get; init; } = "Auto";

    public string Difficulty { get; init; } = "Intermediate";

    public string QuestionType { get; init; } = "Multiple Choice";

    public int QuestionCount { get; init; } = 5;
}
