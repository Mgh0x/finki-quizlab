using StudyForgeAI.Models;

namespace StudyForgeAI.Services.Auth;

public interface IUserAccountService
{
    Task<(bool Success, string? ErrorMessage, AppUser? User)> AuthenticateAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default);

    Task<AppUser?> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<AppUser?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);

    Task<(bool Success, string? ErrorMessage, AppUser? User)> RegisterAsync(
        string fullName,
        string email,
        string password,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string? ErrorMessage)> UpdateProfileAsync(
        Guid userId,
        string fullName,
        string email,
        CancellationToken cancellationToken = default);

    Task<(bool Success, string? ErrorMessage)> ChangePasswordAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default);

    Task<string?> CreatePasswordResetTokenAsync(string email, CancellationToken cancellationToken = default);

    Task<(bool Success, string? ErrorMessage)> ResetPasswordAsync(
        string token,
        string newPassword,
        CancellationToken cancellationToken = default);
}
