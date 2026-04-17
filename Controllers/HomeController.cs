using Microsoft.AspNetCore.Mvc;
using StudyForgeAI.Services;

namespace StudyForgeAI.Controllers;

public sealed class HomeController(IQuizRepositoryService quizRepositoryService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var viewModel = await quizRepositoryService.GetDashboardAsync(cancellationToken);
        return View(viewModel);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    [HttpGet]
    public IActionResult Error()
    {
        return View();
    }
}
