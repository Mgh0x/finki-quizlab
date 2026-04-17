namespace StudyForgeAI.ViewModels;

public sealed class AccountOverviewViewModel
{
    public string FullName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public DateTime CreatedAt { get; init; }

    public DateTime UpdatedAt { get; init; }

    public DateTime? LastLoginAt { get; init; }

    public DateTime? LastPasswordChangedAt { get; init; }

    public DateTime? PasswordResetRequestedAt { get; init; }

    public bool IsLockedOut { get; init; }

    public DateTime? LockoutEndUtc { get; init; }

    public int TotalDocuments { get; init; }

    public int TotalQuizSets { get; init; }

    public int TotalQuestions { get; init; }

    public IReadOnlyCollection<string> RecentSources { get; init; } = [];
}
