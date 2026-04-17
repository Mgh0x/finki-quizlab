namespace StudyForgeAI.Services.Email;

public interface ITransactionalEmailService
{
    Task<(bool Success, string? ErrorMessage)> SendPasswordResetEmailAsync(
        string toEmail,
        string recipientName,
        string resetLink,
        CancellationToken cancellationToken = default);
}
