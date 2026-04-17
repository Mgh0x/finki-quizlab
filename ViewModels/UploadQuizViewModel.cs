using System.ComponentModel.DataAnnotations;

namespace StudyForgeAI.ViewModels;

public sealed class UploadQuizViewModel
{
    [Required(ErrorMessage = "Select a PDF document to continue.")]
    [Display(Name = "PDF document")]
    public IFormFile? PdfFile { get; set; }

    [Required]
    [MaxLength(160)]
    public string Title { get; set; } = string.Empty;

    [Range(3, 20)]
    [Display(Name = "Question count")]
    public int QuestionCount { get; set; } = 8;

    [Required]
    public string Difficulty { get; set; } = "Intermediate";

    [Required]
    [Display(Name = "Question type")]
    public string QuestionType { get; set; } = "Multiple Choice";

    [Required]
    [Display(Name = "Course mode")]
    public string CourseMode { get; set; } = "Auto";

    public int MaxFileSizeInMb { get; set; } = 10;

    public IReadOnlyCollection<string> DifficultyOptions { get; init; } =
        ["Beginner", "Intermediate", "Advanced"];

    public IReadOnlyCollection<string> QuestionTypeOptions { get; init; } =
        ["Multiple Choice", "Concept Recall", "Exam Prep"];

    public IReadOnlyCollection<string> CourseModeOptions { get; init; } =
        ["Auto", "Concept Mastery", "Exam Preparation", "Request Lifecycle", "Architecture Mapping", "State Management"];
}
