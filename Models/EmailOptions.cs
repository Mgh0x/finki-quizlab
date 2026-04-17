namespace StudyForgeAI.Models;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public bool Enabled { get; set; }

    public string Provider { get; set; } = "Resend";

    public string ApiKey { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = "https://api.resend.com/";

    public string FromAddress { get; set; } = "onboarding@resend.dev";

    public string FromName { get; set; } = "FINKI QuizLab";

    public string? ReplyTo { get; set; }

    public bool AllowDevelopmentLinkFallback { get; set; } = true;
}
