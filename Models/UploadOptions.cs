namespace StudyForgeAI.Models;

public sealed class UploadOptions
{
    public const string SectionName = "Upload";

    public int MaxPdfSizeInMb { get; set; } = 10;
}
