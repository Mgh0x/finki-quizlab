using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using StudyForgeAI.Models;

namespace StudyForgeAI.Services.Email;

public sealed class ResendTransactionalEmailService(
    HttpClient httpClient,
    IOptions<EmailOptions> options,
    ILogger<ResendTransactionalEmailService> logger) : ITransactionalEmailService
{
    public async Task<(bool Success, string? ErrorMessage)> SendPasswordResetEmailAsync(
        string toEmail,
        string recipientName,
        string resetLink,
        CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (!settings.Enabled || string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            logger.LogInformation("Transactional email is disabled or missing API key.");
            return (false, "Email delivery is not configured.");
        }

        httpClient.BaseAddress = new Uri(settings.BaseUrl);
        httpClient.DefaultRequestHeaders.Clear();
        httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {settings.ApiKey}");

        var payload = new
        {
            from = $"{settings.FromName} <{settings.FromAddress}>",
            to = new[] { toEmail },
            reply_to = string.IsNullOrWhiteSpace(settings.ReplyTo) ? null : settings.ReplyTo,
            subject = "Reset your FINKI QuizLab password",
            html = BuildPasswordResetHtml(recipientName, resetLink),
            text = BuildPasswordResetText(recipientName, resetLink)
        };

        using var response = await httpClient.PostAsync(
            "emails",
            new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
            cancellationToken);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Resend email request failed with {StatusCode}. Body: {Body}", response.StatusCode, body);
            return (false, "Password reset email could not be sent.");
        }

        logger.LogInformation("Password reset email sent to {Email}.", toEmail);
        return (true, null);
    }

    private static string BuildPasswordResetHtml(string recipientName, string resetLink)
    {
        var safeName = System.Net.WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(recipientName) ? "there" : recipientName);
        var safeLink = System.Net.WebUtility.HtmlEncode(resetLink);

        return $"""
            <div style="margin:0;padding:32px 16px;background:#f8fafc;font-family:'Segoe UI',Arial,sans-serif;color:#0f172a;">
              <div style="max-width:560px;margin:0 auto;background:#ffffff;border:1px solid rgba(148,163,184,0.18);border-radius:24px;padding:32px;box-shadow:0 20px 50px rgba(15,23,42,0.08);">
                <div style="display:inline-block;padding:8px 12px;border-radius:999px;background:rgba(37,99,235,0.1);color:#2563eb;font-size:12px;font-weight:700;letter-spacing:.08em;text-transform:uppercase;">
                  Password reset
                </div>
                <h1 style="margin:18px 0 12px;font-size:32px;line-height:1.05;">Reset your account access</h1>
                <p style="margin:0 0 14px;line-height:1.7;color:#475569;">Hi {safeName},</p>
                <p style="margin:0 0 16px;line-height:1.7;color:#475569;">
                  We received a request to reset the password for your FINKI QuizLab account. Use the button below to choose a new password.
                </p>
                <div style="margin:28px 0;">
                  <a href="{safeLink}" style="display:inline-block;background:#2563eb;color:#ffffff;text-decoration:none;padding:14px 22px;border-radius:999px;font-weight:700;">
                    Reset password
                  </a>
                </div>
                <p style="margin:0 0 12px;line-height:1.7;color:#475569;">
                  This link is valid for 30 minutes. If you did not request a reset, you can safely ignore this email.
                </p>
                <p style="margin:16px 0 0;font-size:13px;line-height:1.7;color:#64748b;">
                  If the button does not open, copy and paste this link into your browser:<br />
                  <span style="color:#2563eb;">{safeLink}</span>
                </p>
              </div>
            </div>
            """;
    }

    private static string BuildPasswordResetText(string recipientName, string resetLink)
    {
        var safeName = string.IsNullOrWhiteSpace(recipientName) ? "there" : recipientName;
        return $"""
            Hi {safeName},

            We received a request to reset the password for your FINKI QuizLab account.

            Use the link below to choose a new password:
            {resetLink}

            This link is valid for 30 minutes. If you did not request a reset, you can ignore this email.
            """;
    }
}
