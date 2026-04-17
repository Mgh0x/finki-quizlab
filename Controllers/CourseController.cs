using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudyForgeAI.Data;
using StudyForgeAI.Models;
using StudyForgeAI.Services.Auth;
using StudyForgeAI.Services;
using StudyForgeAI.ViewModels;

namespace StudyForgeAI.Controllers;

public sealed class CourseController(
    ApplicationDbContext dbContext,
    ICurrentUserService currentUserService,
    ICourseMaterialAnalysisService courseMaterialAnalysisService) : Controller
{
    private static readonly IReadOnlyCollection<(string Title, string Summary, string Status, string ActionName, string[] Keywords)> CourseTopicDefinitions =
    [
        (
            "Communication on the Web",
            "Inspect the live HTTP request, route, query string, headers, and browser data reaching the application.",
            "Strong match",
            nameof(Communication),
            ["http", "request", "response", "client", "server", "browser", "communication", "protocol", "header", "query"]
        ),
        (
            "MVC Architecture",
            "See how requests move through controller, service, repository, view model, and Razor view layers in the application.",
            "Strong match",
            nameof(Mvc),
            ["mvc", "controller", "view", "model", "routing", "action", "razor", "service", "architecture"]
        ),
        (
            "State Management",
            "Compare Session, Cookies, and TempData directly inside the app with a live interactive workflow.",
            "Improved match",
            nameof(State),
            ["state", "session", "cookie", "tempdata", "cache", "persistence", "viewstate"]
        ),
        (
            "Web Forms vs MVC",
            "Clarifies which platform concepts are covered directly by ASP.NET Core MVC and which belong to classic Web Forms.",
            "Clarified",
            nameof(Comparison),
            ["web forms", "server controls", "master page", "viewstate", "theme", "skin", "mvc"]
        )
    ];

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is null)
        {
            return View(new CourseIndexViewModel());
        }

        var userId = currentUserService.UserId.Value;

        var documents = await dbContext.QuizDocuments
            .AsNoTracking()
            .Include(x => x.QuizSets)
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.UploadedAt)
            .ToListAsync(cancellationToken);

        var profiles = documents
            .Select(document => new
            {
                Document = document,
                Profile = courseMaterialAnalysisService.Analyze(document.ExtractedText)
            })
            .ToList();

        var topicCards = CourseTopicDefinitions
            .Select(definition =>
            {
                var matchingDocuments = profiles.Count(entry => MatchesTopic(entry.Profile, entry.Document, definition.Keywords));
                var coverageNote = matchingDocuments == 0
                    ? "No uploaded material has been matched to this topic yet."
                    : $"{matchingDocuments} uploaded material file(s) currently map to this topic.";

                return new CourseTopicCardViewModel
                {
                    Title = definition.Title,
                    Summary = definition.Summary,
                    Status = definition.Status,
                    CoverageNote = coverageNote,
                    MatchingDocumentCount = matchingDocuments,
                    ActionName = definition.ActionName
                };
            })
            .ToList();

        var recentMaterials = profiles
            .Take(4)
            .Select(entry => new CourseMaterialMatchViewModel
            {
                FileName = entry.Document.FileName,
                Summary = entry.Profile.Summary,
                BestTopic = ResolveBestTopic(entry.Profile, entry.Document),
                QuizSetCount = entry.Document.QuizSets.Count
            })
            .ToList();

        var keyTerms = profiles
            .SelectMany(entry => entry.Profile.KeyTerms)
            .GroupBy(term => term, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key)
            .Take(8)
            .Select(group => group.Key)
            .ToList();

        return View(new CourseIndexViewModel
        {
            TotalDocuments = documents.Count,
            TotalQuizSets = documents.Sum(document => document.QuizSets.Count),
            TotalDetectedTopics = profiles.Sum(entry => entry.Profile.Topics.Count),
            KeyTerms = keyTerms,
            RecentMaterials = recentMaterials,
            Topics = topicCards
        });
    }

    [HttpGet]
    public IActionResult Communication(string? topic)
    {
        var viewModel = new RequestDiagnosticsViewModel
        {
            Method = Request.Method,
            Scheme = Request.Scheme,
            Host = string.IsNullOrWhiteSpace(Request.Host.Value) ? "(empty)" : Request.Host.Value,
            Path = Request.Path.Value ?? "/",
            QueryString = string.IsNullOrWhiteSpace(Request.QueryString.Value) ? "(empty)" : Request.QueryString.Value!,
            UserAgent = string.IsNullOrWhiteSpace(Request.Headers.UserAgent.ToString()) ? "(not provided)" : Request.Headers.UserAgent.ToString(),
            QueryTopic = topic ?? string.Empty,
            Headers = Request.Headers
                .Take(10)
                .Select(x => new KeyValuePair<string, string>(x.Key, x.Value.ToString()))
                .ToList()
        };

        return View(viewModel);
    }

    [HttpGet]
    public IActionResult State()
    {
        return View(BuildStateViewModel());
    }

    [ValidateAntiForgeryToken]
    [HttpPost]
    public IActionResult State(StateManagementViewModel input)
    {
        if (!ModelState.IsValid)
        {
            return View(BuildStateViewModel(input.SubmittedValue));
        }

        HttpContext.Session.SetString("CourseDemo.SessionValue", input.SubmittedValue);
        Response.Cookies.Append("CourseDemo.CookieValue", input.SubmittedValue, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            Expires = DateTimeOffset.UtcNow.AddMinutes(30)
        });
        TempData["CourseDemo.TempDataValue"] = input.SubmittedValue;

        return RedirectToAction(nameof(State));
    }

    [HttpGet]
    public IActionResult Mvc()
    {
        return View(new MvcFlowViewModel
        {
            FlowSteps =
            [
                "Browser sends an HTTP request to a route such as /Upload.",
                "ASP.NET Core routing selects the matching controller action.",
                "The controller validates input and delegates work to services.",
                "Services perform PDF extraction, AI generation, and persistence.",
                "A view model or entity is passed to a Razor view.",
                "The Razor view renders HTML back to the browser."
            ],
            ProjectMappings =
            [
                new("Controller", "UploadController, QuizController, HistoryController"),
                new("Service Layer", "PdfTextExtractionService, OpenAiQuizGenerationService, QuizRepositoryService"),
                new("Data Layer", "ApplicationDbContext with EF Core"),
                new("Views", "Razor pages under Views/"),
                new("State", "TempData, Session, Cookies, SQLite persistence"),
                new("Routing", "Configured in Program.cs with default MVC route")
            ]
        });
    }

    [HttpGet]
    public IActionResult Comparison()
    {
        return View();
    }

    private StateManagementViewModel BuildStateViewModel(string? submittedValue = null)
    {
        return new StateManagementViewModel
        {
            SubmittedValue = submittedValue ?? string.Empty,
            SessionValue = HttpContext.Session.GetString("CourseDemo.SessionValue") ?? "Not set",
            CookieValue = Request.Cookies["CourseDemo.CookieValue"] ?? "Not set",
            TempDataValue = TempData.Peek("CourseDemo.TempDataValue") as string ?? "Not set"
        };
    }

    private static bool MatchesTopic(CourseMaterialProfile profile, QuizDocument document, IReadOnlyCollection<string> keywords)
    {
        var combinedText = string.Join(' ', profile.KeyTerms)
            + ' '
            + profile.Summary
            + ' '
            + string.Join(' ', profile.Topics.Select(topic => topic.Title))
            + ' '
            + document.FileName;

        return keywords.Any(keyword => combinedText.Contains(keyword, StringComparison.OrdinalIgnoreCase));
    }

    private static string ResolveBestTopic(CourseMaterialProfile profile, QuizDocument document)
    {
        var bestMatch = CourseTopicDefinitions
            .Select(definition => new
            {
                definition.Title,
                Score = definition.Keywords.Count(keyword =>
                    profile.Summary.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    document.FileName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    profile.KeyTerms.Any(term => term.Contains(keyword, StringComparison.OrdinalIgnoreCase)) ||
                    profile.Topics.Any(topic => topic.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase)))
            })
            .OrderByDescending(entry => entry.Score)
            .FirstOrDefault();

        return bestMatch is null || bestMatch.Score == 0
            ? "General source material"
            : bestMatch.Title;
    }
}
