using StudyForgeAI.Models;

namespace StudyForgeAI.Services.AI;

public interface IQuizGenerationService
{
    Task<IReadOnlyCollection<QuizQuestion>> GenerateQuizAsync(
        string extractedText,
        QuizGenerationRequest request,
        CancellationToken cancellationToken = default);
}
