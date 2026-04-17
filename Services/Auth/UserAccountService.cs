using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudyForgeAI.Data;
using StudyForgeAI.Models;
using System.Security.Cryptography;
using System.Text;

namespace StudyForgeAI.Services.Auth;

public sealed class UserAccountService(
    ApplicationDbContext dbContext,
    IPasswordHasher<AppUser> passwordHasher) : IUserAccountService
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    public Task<AppUser?> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return dbContext.AppUsers.FirstOrDefaultAsync(x => x.Id == userId, cancellationToken);
    }

    public Task<AppUser?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToUpperInvariant();
        return dbContext.AppUsers.FirstOrDefaultAsync(x => x.Email == normalizedEmail, cancellationToken);
    }

    public async Task<(bool Success, string? ErrorMessage, AppUser? User)> AuthenticateAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToUpperInvariant();

        var user = await dbContext.AppUsers
            .FirstOrDefaultAsync(x => x.Email == normalizedEmail, cancellationToken);

        if (user is null)
        {
            return (false, "Incorrect email or password.", null);
        }

        if (user.LockoutEndUtc is not null && user.LockoutEndUtc > DateTime.UtcNow)
        {
            var remainingMinutes = Math.Max(1, (int)Math.Ceiling((user.LockoutEndUtc.Value - DateTime.UtcNow).TotalMinutes));
            return (false, $"Too many failed attempts. Try again in about {remainingMinutes} minute(s).", null);
        }

        var verificationResult = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (verificationResult == PasswordVerificationResult.Failed)
        {
            user.FailedLoginCount += 1;
            user.UpdatedAt = DateTime.UtcNow;

            if (user.FailedLoginCount >= MaxFailedAttempts)
            {
                user.LockoutEndUtc = DateTime.UtcNow.Add(LockoutDuration);
                user.FailedLoginCount = 0;
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            return user.LockoutEndUtc is not null && user.LockoutEndUtc > DateTime.UtcNow
                ? (false, "Too many failed attempts. Your account is temporarily locked.", null)
                : (false, "Incorrect email or password.", null);
        }

        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        user.LastLoginAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return (true, null, user);
    }

    public async Task<(bool Success, string? ErrorMessage, AppUser? User)> RegisterAsync(
        string fullName,
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToUpperInvariant();

        var exists = await dbContext.AppUsers.AnyAsync(x => x.Email == normalizedEmail, cancellationToken);
        if (exists)
        {
            return (false, "An account with this email already exists.", null);
        }

        var passwordPolicyError = ValidatePassword(password);
        if (passwordPolicyError is not null)
        {
            return (false, passwordPolicyError, null);
        }

        var user = new AppUser
        {
            FullName = fullName.Trim(),
            Email = normalizedEmail,
            LastPasswordChangedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        user.PasswordHash = passwordHasher.HashPassword(user, password);

        dbContext.AppUsers.Add(user);
        await dbContext.SaveChangesAsync(cancellationToken);

        return (true, null, user);
    }

    public async Task<(bool Success, string? ErrorMessage)> UpdateProfileAsync(
        Guid userId,
        string fullName,
        string email,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.AppUsers.FirstOrDefaultAsync(x => x.Id == userId, cancellationToken);
        if (user is null)
        {
            return (false, "The account could not be found.");
        }

        var normalizedEmail = email.Trim().ToUpperInvariant();
        var emailTaken = await dbContext.AppUsers
            .AnyAsync(x => x.Email == normalizedEmail && x.Id != userId, cancellationToken);

        if (emailTaken)
        {
            return (false, "Another account is already using this email.");
        }

        user.FullName = fullName.Trim();
        user.Email = normalizedEmail;
        user.UpdatedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return (true, null);
    }

    public async Task<(bool Success, string? ErrorMessage)> ChangePasswordAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        var user = await dbContext.AppUsers.FirstOrDefaultAsync(x => x.Id == userId, cancellationToken);
        if (user is null)
        {
            return (false, "The account could not be found.");
        }

        var verificationResult = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, currentPassword);
        if (verificationResult == PasswordVerificationResult.Failed)
        {
            return (false, "The current password is incorrect.");
        }

        var passwordPolicyError = ValidatePassword(newPassword);
        if (passwordPolicyError is not null)
        {
            return (false, passwordPolicyError);
        }

        user.PasswordHash = passwordHasher.HashPassword(user, newPassword);
        user.PasswordResetTokenHash = null;
        user.PasswordResetRequestedAt = null;
        user.PasswordResetTokenExpiresAt = null;
        user.LastPasswordChangedAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return (true, null);
    }

    public async Task<string?> CreatePasswordResetTokenAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToUpperInvariant();
        var user = await dbContext.AppUsers.FirstOrDefaultAsync(x => x.Email == normalizedEmail, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('=');

        user.PasswordResetTokenHash = ComputeHash(token);
        user.PasswordResetRequestedAt = DateTime.UtcNow;
        user.PasswordResetTokenExpiresAt = DateTime.UtcNow.AddMinutes(30);
        user.UpdatedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return token;
    }

    public async Task<(bool Success, string? ErrorMessage)> ResetPasswordAsync(
        string token,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return (false, "The reset token is missing.");
        }

        var tokenHash = ComputeHash(token);
        var user = await dbContext.AppUsers.FirstOrDefaultAsync(
            x => x.PasswordResetTokenHash == tokenHash,
            cancellationToken);

        if (user is null || user.PasswordResetTokenExpiresAt is null || user.PasswordResetTokenExpiresAt < DateTime.UtcNow)
        {
            return (false, "This reset link is invalid or has expired.");
        }

        var passwordPolicyError = ValidatePassword(newPassword);
        if (passwordPolicyError is not null)
        {
            return (false, passwordPolicyError);
        }

        user.PasswordHash = passwordHasher.HashPassword(user, newPassword);
        user.PasswordResetTokenHash = null;
        user.PasswordResetRequestedAt = null;
        user.PasswordResetTokenExpiresAt = null;
        user.LastPasswordChangedAt = DateTime.UtcNow;
        user.UpdatedAt = DateTime.UtcNow;
        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        await dbContext.SaveChangesAsync(cancellationToken);
        return (true, null);
    }

    private static string? ValidatePassword(string password)
    {
        if (password.Length < 8)
        {
            return "Use at least 8 characters for your password.";
        }

        if (!password.Any(char.IsUpper))
        {
            return "Password must include at least one uppercase letter.";
        }

        if (!password.Any(char.IsLower))
        {
            return "Password must include at least one lowercase letter.";
        }

        if (!password.Any(char.IsDigit))
        {
            return "Password must include at least one number.";
        }

        return null;
    }

    private static string ComputeHash(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes);
    }
}
