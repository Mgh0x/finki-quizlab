using System.ComponentModel.DataAnnotations;

namespace StudyForgeAI.Models;

public sealed class QuizQuestion
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid QuizSetId { get; set; }

    [Required]
    public string QuestionText { get; set; } = string.Empty;

    [Required]
    [MaxLength(32)]
    public string Type { get; set; } = "Multiple Choice";

    [Required]
    [MaxLength(32)]
    public string Difficulty { get; set; } = "Intermediate";

    [MaxLength(400)]
    public string? OptionA { get; set; }

    [MaxLength(400)]
    public string? OptionB { get; set; }

    [MaxLength(400)]
    public string? OptionC { get; set; }

    [MaxLength(400)]
    public string? OptionD { get; set; }

    [Required]
    [MaxLength(128)]
    public string CorrectAnswer { get; set; } = string.Empty;

    [Required]
    public string Explanation { get; set; } = string.Empty;

    public QuizSet? QuizSet { get; set; }
}
