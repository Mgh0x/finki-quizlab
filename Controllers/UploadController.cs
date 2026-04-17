using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using StudyForgeAI.Models;
using StudyForgeAI.Services;
using StudyForgeAI.Services.AI;
using StudyForgeAI.Services.PDF;
using StudyForgeAI.ViewModels;

namespace StudyForgeAI.Controllers;

[Authorize]
public sealed class UploadController(
    IPdfTextExtractionService pdfTextExtractionService,
    IQuizGenerationService quizGenerationService,
    IQuizRepositoryService quizRepositoryService,
    IOptions<UploadOptions> uploadOptions,
    ILogger<UploadController> logger) : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View(new UploadQuizViewModel
        {
            Title = "Study set",
            MaxFileSizeInMb = uploadOptions.Value.MaxPdfSizeInMb
        });
    }

    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<IActionResult> Index(UploadQuizViewModel viewModel, CancellationToken cancellationToken)
    {
        viewModel.MaxFileSizeInMb = uploadOptions.Value.MaxPdfSizeInMb;

        if (viewModel.PdfFile is null)
        {
            ModelState.AddModelError(nameof(viewModel.PdfFile), "A PDF document is required.");
        }

        if (viewModel.PdfFile is not null &&
            !string.Equals(Path.GetExtension(viewModel.PdfFile.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(viewModel.PdfFile), "Only PDF uploads are supported.");
        }

        if (!ModelState.IsValid)
        {
            return View(viewModel);
        }

        try
        {
            var extractedDocument = await pdfTextExtractionService.ExtractAsync(viewModel.PdfFile!, cancellationToken);
            var request = new QuizGenerationRequest
            {
                Title = viewModel.Title,
                CourseMode = viewModel.CourseMode,
                Difficulty = viewModel.Difficulty,
                QuestionType = viewModel.QuestionType,
                QuestionCount = viewModel.QuestionCount
            };

            var questions = await quizGenerationService.GenerateQuizAsync(extractedDocument.ExtractedText, request, cancellationToken);
            var quizSet = await quizRepositoryService.SaveQuizSetAsync(extractedDocument, request, questions, cancellationToken);

            TempData["ToastMessage"] = "Quiz generated successfully.";
            TempData["ToastType"] = "success";
            return RedirectToAction("Details", "Quiz", new { id = quizSet.Id });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to generate quiz from upload.");
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(viewModel);
        }
    }
}
