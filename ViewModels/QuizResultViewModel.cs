using StudyForgeAI.Models;

namespace StudyForgeAI.ViewModels;

public sealed class QuizResultViewModel
{
    public QuizSet QuizSet { get; init; } = new();

    public CourseMaterialProfile CourseProfile { get; init; } = new();

    public int MultipleChoiceCount =>
        QuizSet.Questions.Count(x => x.Type.Contains("multiple", StringComparison.OrdinalIgnoreCase));

    public int ConceptCount => CourseProfile.Topics.Count;

    public int KeyTermCount => CourseProfile.KeyTerms.Count;
}
