using System.ComponentModel.DataAnnotations;

namespace StudyForgeAI.Models;

public sealed class QuizDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(260)]
    public string FileName { get; set; } = string.Empty;

    [Required]
    [MaxLength(512)]
    public string StoredFilePath { get; set; } = string.Empty;

    [Required]
    public string ExtractedText { get; set; } = string.Empty;

    [Required]
    public Guid UserId { get; set; }

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public AppUser? User { get; set; }

    public ICollection<QuizSet> QuizSets { get; set; } = new List<QuizSet>();
}
