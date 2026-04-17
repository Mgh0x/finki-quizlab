using StudyForgeAI.Models;
using StudyForgeAI.ViewModels;

namespace StudyForgeAI.Services;

public interface IQuizRepositoryService
{
    Task<DashboardViewModel> GetDashboardAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<QuizSet>> GetQuizHistoryAsync(CancellationToken cancellationToken = default);

    Task<QuizSet?> GetQuizSetAsync(Guid quizSetId, CancellationToken cancellationToken = default);

    Task<QuizSet> SaveQuizSetAsync(
        PdfTextExtractionResult documentResult,
        QuizGenerationRequest request,
        IReadOnlyCollection<QuizQuestion> questions,
        CancellationToken cancellationToken = default);

    Task<QuizSet> SaveRegeneratedQuizSetAsync(
        QuizDocument document,
        QuizGenerationRequest request,
        IReadOnlyCollection<QuizQuestion> questions,
        CancellationToken cancellationToken = default);

    Task<AccountOverviewViewModel?> GetAccountOverviewAsync(CancellationToken cancellationToken = default);
}
