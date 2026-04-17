using Microsoft.AspNetCore.Mvc;

namespace StudyForgeAI.Controllers;

public sealed class ProjectInfoController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View();
    }
}
