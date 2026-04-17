namespace StudyForgeAI.Models;

public sealed class CourseMaterialProfile
{
    public string Summary { get; init; } = string.Empty;

    public string DocumentLanguage { get; init; } = "en";

    public IReadOnlyCollection<string> KeyTerms { get; init; } = [];

    public IReadOnlyCollection<CourseTopicSection> Topics { get; init; } = [];

    public IReadOnlyCollection<CourseConceptSection> Concepts { get; init; } = [];
}

public sealed class CourseTopicSection
{
    public string Title { get; init; } = string.Empty;

    public string ContentType { get; init; } = string.Empty;

    public string Excerpt { get; init; } = string.Empty;
}

public sealed class CourseConceptSection
{
    public string Title { get; init; } = string.Empty;

    public string ContentType { get; init; } = string.Empty;

    public string Fact { get; init; } = string.Empty;

    public IReadOnlyCollection<string> Keywords { get; init; } = [];
}
