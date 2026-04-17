using Microsoft.EntityFrameworkCore;
using StudyForgeAI.Data;
using StudyForgeAI.Models;
using StudyForgeAI.Services.Auth;
using StudyForgeAI.ViewModels;

namespace StudyForgeAI.Services;

public sealed class QuizRepositoryService(
    ApplicationDbContext dbContext,
    ICurrentUserService currentUserService) : IQuizRepositoryService
{
    public async Task<DashboardViewModel> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        if (!currentUserService.IsAuthenticated || currentUserService.UserId is null)
        {
            return new DashboardViewModel
            {
                IsAuthenticated = false,
                WorkspaceLabel = "your workspace",
                Highlights = BuildHighlights([], null)
            };
        }

        var userId = currentUserService.UserId.Value;

        var totalDocuments = await dbContext.QuizDocuments.CountAsync(x => x.UserId == userId, cancellationToken);
        var totalQuizSets = await dbContext.QuizSets.CountAsync(x => x.Document != null && x.Document.UserId == userId, cancellationToken);
        var totalQuestions = await dbContext.QuizQuestions.CountAsync(x => x.QuizSet != null && x.QuizSet.Document != null && x.QuizSet.Document.UserId == userId, cancellationToken);

        var recentSets = await dbContext.QuizSets
            .AsNoTracking()
            .Include(x => x.Document)
            .Include(x => x.Questions)
            .Where(x => x.Document != null && x.Document.UserId == userId)
            .OrderByDescending(x => x.CreatedAt)
            .Take(5)
            .ToListAsync(cancellationToken);

        var historySnapshot = await dbContext.QuizSets
            .AsNoTracking()
            .Include(x => x.Document)
            .Include(x => x.Questions)
            .Where(x => x.Document != null && x.Document.UserId == userId)
            .ToListAsync(cancellationToken);

        var latestCreatedAt = historySnapshot
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => (DateTime?)x.CreatedAt)
            .FirstOrDefault();

        var topSources = historySnapshot
            .Where(x => x.Document is not null)
            .GroupBy(x => x.Document!.FileName)
            .Select(group => new DashboardSourceViewModel
            {
                FileName = group.Key,
                QuizSetCount = group.Count(),
                QuestionCount = group.Sum(x => x.Questions.Count)
            })
            .OrderByDescending(x => x.QuizSetCount)
            .ThenByDescending(x => x.QuestionCount)
            .Take(3)
            .ToList();

        return new DashboardViewModel
        {
            IsAuthenticated = true,
            WorkspaceLabel = $"{currentUserService.DisplayName}'s workspace",
            TotalDocuments = totalDocuments,
            TotalQuizSets = totalQuizSets,
            TotalQuestions = totalQuestions,
            AverageQuestionsPerQuiz = totalQuizSets == 0 ? 0 : Math.Round((double)totalQuestions / totalQuizSets, 1),
            LatestQuizCreatedAt = latestCreatedAt,
            Highlights = BuildHighlights(historySnapshot, latestCreatedAt),
            TopSources = topSources,
            RecentQuizSets = recentSets.Select(QuizSummaryViewModel.FromEntity).ToList()
        };
    }

    public async Task<IReadOnlyList<QuizSet>> GetQuizHistoryAsync(CancellationToken cancellationToken = default)
    {
        if (currentUserService.UserId is null)
        {
            return [];
        }

        var userId = currentUserService.UserId.Value;

        return await dbContext.QuizSets
            .AsNoTracking()
            .Include(x => x.Document)
            .Include(x => x.Questions)
            .Where(x => x.Document != null && x.Document.UserId == userId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public Task<QuizSet?> GetQuizSetAsync(Guid quizSetId, CancellationToken cancellationToken = default)
    {
        if (currentUserService.UserId is null)
        {
            return Task.FromResult<QuizSet?>(null);
        }

        var userId = currentUserService.UserId.Value;

        return dbContext.QuizSets
            .AsNoTracking()
            .Include(x => x.Document)
            .Include(x => x.Questions)
            .FirstOrDefaultAsync(x => x.Id == quizSetId && x.Document != null && x.Document.UserId == userId, cancellationToken);
    }

    public async Task<QuizSet> SaveQuizSetAsync(
        PdfTextExtractionResult documentResult,
        QuizGenerationRequest request,
        IReadOnlyCollection<QuizQuestion> questions,
        CancellationToken cancellationToken = default)
    {
        if (currentUserService.UserId is null)
        {
            throw new InvalidOperationException("A signed-in account is required to save quiz data.");
        }

        var document = new QuizDocument
        {
            FileName = documentResult.FileName,
            StoredFilePath = documentResult.StoredFilePath,
            ExtractedText = documentResult.ExtractedText,
            UserId = currentUserService.UserId.Value
        };

        var quizSet = BuildQuizSet(document, request, questions);

        dbContext.QuizDocuments.Add(document);
        dbContext.QuizSets.Add(quizSet);
        await dbContext.SaveChangesAsync(cancellationToken);

        return quizSet;
    }

    public async Task<QuizSet> SaveRegeneratedQuizSetAsync(
        QuizDocument document,
        QuizGenerationRequest request,
        IReadOnlyCollection<QuizQuestion> questions,
        CancellationToken cancellationToken = default)
    {
        if (currentUserService.UserId is null)
        {
            throw new InvalidOperationException("A signed-in account is required to save quiz data.");
        }

        var trackedDocument = await dbContext.QuizDocuments
            .FirstAsync(x => x.Id == document.Id && x.UserId == currentUserService.UserId.Value, cancellationToken);
        var quizSet = BuildQuizSet(trackedDocument, request, questions);
        dbContext.QuizSets.Add(quizSet);
        await dbContext.SaveChangesAsync(cancellationToken);
        return quizSet;
    }

    public async Task<AccountOverviewViewModel?> GetAccountOverviewAsync(CancellationToken cancellationToken = default)
    {
        if (currentUserService.UserId is null)
        {
            return null;
        }

        var userId = currentUserService.UserId.Value;

        var user = await dbContext.AppUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == userId, cancellationToken);

        if (user is null)
        {
            return null;
        }

        var documents = await dbContext.QuizDocuments
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .Include(x => x.QuizSets)
            .ToListAsync(cancellationToken);

        var quizSets = await dbContext.QuizSets
            .AsNoTracking()
            .Where(x => x.Document != null && x.Document.UserId == userId)
            .Include(x => x.Questions)
            .Include(x => x.Document)
            .ToListAsync(cancellationToken);

        return new AccountOverviewViewModel
        {
            FullName = user.FullName,
            Email = user.Email,
            CreatedAt = user.CreatedAt,
            UpdatedAt = user.UpdatedAt,
            LastLoginAt = user.LastLoginAt,
            LastPasswordChangedAt = user.LastPasswordChangedAt,
            PasswordResetRequestedAt = user.PasswordResetRequestedAt,
            IsLockedOut = user.LockoutEndUtc is not null && user.LockoutEndUtc > DateTime.UtcNow,
            LockoutEndUtc = user.LockoutEndUtc,
            TotalDocuments = documents.Count,
            TotalQuizSets = quizSets.Count,
            TotalQuestions = quizSets.Sum(x => x.Questions.Count),
            RecentSources = documents
                .OrderByDescending(x => x.UploadedAt)
                .Take(4)
                .Select(x => x.FileName)
                .ToList()
        };
    }

    private static QuizSet BuildQuizSet(QuizDocument document, QuizGenerationRequest request, IReadOnlyCollection<QuizQuestion> questions)
    {
        var quizSet = new QuizSet
        {
            Title = string.IsNullOrWhiteSpace(request.Title) ? Path.GetFileNameWithoutExtension(document.FileName) : request.Title.Trim(),
            Document = document,
            Difficulty = request.Difficulty,
            QuestionType = request.QuestionType,
            QuestionCount = questions.Count
        };

        foreach (var question in questions)
        {
            quizSet.Questions.Add(question);
        }

        return quizSet;
    }

    private static IReadOnlyCollection<DashboardHighlightViewModel> BuildHighlights(IReadOnlyCollection<QuizSet> quizSets, DateTime? latestCreatedAt)
    {
        if (quizSets.Count == 0)
        {
            return
            [
                new DashboardHighlightViewModel
                {
                    Label = "Ready to start",
                    Value = "Upload a PDF source",
                    SupportingText = "The dashboard will summarize your strongest content clusters after the first generation."
                },
                new DashboardHighlightViewModel
                {
                    Label = "Best fit",
                    Value = "Structured reference docs",
                    SupportingText = "Guides, notes, handbooks, and topic summaries work especially well for grounded quiz generation."
                }
            ];
        }

        var mostCommonDifficulty = quizSets
            .GroupBy(x => x.Difficulty)
            .OrderByDescending(x => x.Count())
            .Select(x => x.Key)
            .FirstOrDefault() ?? "Intermediate";

        var mostCommonType = quizSets
            .GroupBy(x => x.QuestionType)
            .OrderByDescending(x => x.Count())
            .Select(x => x.Key)
            .FirstOrDefault() ?? "Multiple Choice";

        return
        [
            new DashboardHighlightViewModel
            {
                Label = "Preferred difficulty",
                Value = mostCommonDifficulty,
                SupportingText = "Your generated sets currently lean toward this challenge level."
            },
            new DashboardHighlightViewModel
            {
                Label = "Primary question format",
                Value = mostCommonType,
                SupportingText = "This is the most frequently generated study format in your workspace."
            },
            new DashboardHighlightViewModel
            {
                Label = "Latest generation",
                Value = latestCreatedAt?.ToLocalTime().ToString("dd MMM yyyy HH:mm") ?? "Not available",
                SupportingText = "Use quiz history to reopen, compare, and export prior generations."
            }
        ];
    }
}
