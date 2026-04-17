using System.ComponentModel.DataAnnotations;

namespace StudyForgeAI.ViewModels;

public sealed class CourseIndexViewModel
{
    public int TotalDocuments { get; init; }

    public int TotalQuizSets { get; init; }

    public int TotalDetectedTopics { get; init; }

    public IReadOnlyCollection<string> KeyTerms { get; init; } = [];

    public IReadOnlyCollection<CourseMaterialMatchViewModel> RecentMaterials { get; init; } = [];

    public IReadOnlyCollection<CourseTopicCardViewModel> Topics { get; init; } = [];
}

public sealed class CourseTopicCardViewModel
{
    public string Title { get; init; } = string.Empty;

    public string Summary { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public string CoverageNote { get; init; } = string.Empty;

    public int MatchingDocumentCount { get; init; }

    public string ActionName { get; init; } = string.Empty;
}

public sealed class CourseMaterialMatchViewModel
{
    public string FileName { get; init; } = string.Empty;

    public string Summary { get; init; } = string.Empty;

    public string BestTopic { get; init; } = string.Empty;

    public int QuizSetCount { get; init; }
}

public sealed class RequestDiagnosticsViewModel
{
    public string Method { get; init; } = string.Empty;

    public string Scheme { get; init; } = string.Empty;

    public string Host { get; init; } = string.Empty;

    public string Path { get; init; } = string.Empty;

    public string QueryString { get; init; } = string.Empty;

    public string UserAgent { get; init; } = string.Empty;

    public IReadOnlyCollection<KeyValuePair<string, string>> Headers { get; init; } = [];

    public string QueryTopic { get; init; } = string.Empty;
}

public sealed class StateManagementViewModel
{
    [Display(Name = "Value")]
    [Required]
    public string SubmittedValue { get; set; } = string.Empty;

    public string SessionValue { get; init; } = "Not set";

    public string CookieValue { get; init; } = "Not set";

    public string TempDataValue { get; init; } = "Not set";
}

public sealed class MvcFlowViewModel
{
    public IReadOnlyCollection<string> FlowSteps { get; init; } = [];

    public IReadOnlyCollection<KeyValuePair<string, string>> ProjectMappings { get; init; } = [];
}
