using StudyForgeAI.Models;

namespace StudyForgeAI.Services.PDF;

public interface IPdfTextExtractionService
{
    Task<PdfTextExtractionResult> ExtractAsync(IFormFile file, CancellationToken cancellationToken = default);
}
