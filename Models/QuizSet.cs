using System.ComponentModel.DataAnnotations;

namespace StudyForgeAI.Models;

public sealed class QuizSet
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(160)]
    public string Title { get; set; } = string.Empty;

    [Required]
    public Guid DocumentId { get; set; }

    [Required]
    [MaxLength(32)]
    public string Difficulty { get; set; } = "Intermediate";

    [Required]
    [MaxLength(32)]
    public string QuestionType { get; set; } = "Multiple Choice";

    [Range(1, 50)]
    public int QuestionCount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public QuizDocument? Document { get; set; }

    public ICollection<QuizQuestion> Questions { get; set; } = new List<QuizQuestion>();
}
