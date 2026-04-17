namespace StudyForgeAI.Models;

public sealed class PdfTextExtractionResult
{
    public string FileName { get; init; } = string.Empty;

    public string StoredFilePath { get; init; } = string.Empty;

    public string ExtractedText { get; init; } = string.Empty;
}
