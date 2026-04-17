using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using StudyForgeAI.Models;
using UglyToad.PdfPig;

namespace StudyForgeAI.Services.PDF;

public sealed partial class PdfTextExtractionService(
    IWebHostEnvironment environment,
    IOptions<UploadOptions> uploadOptions,
    ILogger<PdfTextExtractionService> logger) : IPdfTextExtractionService
{
    public async Task<PdfTextExtractionResult> ExtractAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        if (file.Length <= 0)
        {
            throw new InvalidOperationException("The uploaded PDF is empty.");
        }

        var maxSizeBytes = uploadOptions.Value.MaxPdfSizeInMb * 1024L * 1024L;
        if (file.Length > maxSizeBytes)
        {
            throw new InvalidOperationException($"The uploaded PDF exceeds the {uploadOptions.Value.MaxPdfSizeInMb} MB size limit.");
        }

        if (!string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Only PDF files are supported.");
        }

        var uploadsRoot = Path.Combine(environment.ContentRootPath, "App_Data", "uploads");
        Directory.CreateDirectory(uploadsRoot);

        var safeFileName = $"{Guid.NewGuid():N}-{Path.GetFileName(file.FileName)}";
        var absolutePath = Path.Combine(uploadsRoot, safeFileName);

        await using (var outputStream = File.Create(absolutePath))
        {
            await file.CopyToAsync(outputStream, cancellationToken);
        }

        try
        {
            using var fileStream = File.OpenRead(absolutePath);
            using var document = PdfDocument.Open(fileStream);
            var builder = new StringBuilder();

            foreach (var page in document.GetPages())
            {
                cancellationToken.ThrowIfCancellationRequested();
                builder.AppendLine(page.Text);
            }

            var normalizedText = NormalizeExtractedText(builder.ToString());
            if (string.IsNullOrWhiteSpace(normalizedText))
            {
                throw new InvalidOperationException("No readable text was found in the uploaded PDF.");
            }

            return new PdfTextExtractionResult
            {
                FileName = Path.GetFileName(file.FileName),
                StoredFilePath = Path.Combine("App_Data", "uploads", safeFileName),
                ExtractedText = normalizedText
            };
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            logger.LogWarning(ex, "PDF parsing failed for file {FileName}", file.FileName);
            throw new InvalidOperationException("The uploaded file could not be read as a valid PDF.");
        }
    }

    private static string NormalizeExtractedText(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return string.Empty;
        }

        var sanitized = rawText.Replace("\0", string.Empty);
        sanitized = CommonPdfNoiseRegex().Replace(sanitized, " ");
        sanitized = DecorativeBulletRegex().Replace(sanitized, Environment.NewLine + "- ");
        sanitized = SectionBoundaryRegex().Replace(sanitized, "$1" + Environment.NewLine + "$2");
        sanitized = MidSentenceUrlRegex().Replace(sanitized, Environment.NewLine + "$1");
        sanitized = InvalidControlCharactersRegex().Replace(sanitized, " ");
        sanitized = MultipleNewLinesRegex().Replace(sanitized, Environment.NewLine);
        sanitized = MultipleWhitespaceRegex().Replace(sanitized, " ");
        sanitized = SentenceBoundaryRegex().Replace(sanitized, "$1" + Environment.NewLine);
        sanitized = ListBoundaryRegex().Replace(sanitized, Environment.NewLine + "$1");

        return sanitized.Trim();
    }

    [GeneratedRegex(@"[\u0001-\u0008\u000B\u000C\u000E-\u001F]")]
    private static partial Regex InvalidControlCharactersRegex();

    [GeneratedRegex(@"©\s*Copyright\s+SELA\s+software\s*&\s*Education\s+Labs\s+Ltd\.?\s*14-18\s+Baruch\s+Hirsch\s+St\.?\s*Bnei\s+Brak\s+51202\s+Israel", RegexOptions.IgnoreCase)]
    private static partial Regex CommonPdfNoiseRegex();

    [GeneratedRegex(@"[•▪◦]+")]
    private static partial Regex DecorativeBulletRegex();

    [GeneratedRegex(@"(MVC\s+Шаблон)(Чекор\s+\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex SectionBoundaryRegex();

    [GeneratedRegex(@"(https?://[^\s]+)", RegexOptions.IgnoreCase)]
    private static partial Regex MidSentenceUrlRegex();

    [GeneratedRegex(@"(\.|\?|\!)\s+(?=\p{Lu}|\p{IsCyrillic})")]
    private static partial Regex SentenceBoundaryRegex();

    [GeneratedRegex(@"(?<!^)(-\s+[^\r\n]+)")]
    private static partial Regex ListBoundaryRegex();

    [GeneratedRegex(@"(\r?\n){2,}")]
    private static partial Regex MultipleNewLinesRegex();

    [GeneratedRegex(@"[^\S\r\n]{2,}")]
    private static partial Regex MultipleWhitespaceRegex();
}
