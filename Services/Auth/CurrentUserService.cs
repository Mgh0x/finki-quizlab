using System.Security.Claims;

namespace StudyForgeAI.Services.Auth;

public sealed class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
{
    public bool IsAuthenticated => httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated == true;

    public Guid? UserId
    {
        get
        {
            var rawValue = httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(rawValue, out var userId) ? userId : null;
        }
    }

    public string DisplayName => httpContextAccessor.HttpContext?.User.Identity?.Name?.Trim() ?? "Guest";
}
