namespace StudyForgeAI.Services.Auth;

public interface ICurrentUserService
{
    bool IsAuthenticated { get; }

    Guid? UserId { get; }

    string DisplayName { get; }
}
