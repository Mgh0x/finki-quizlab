namespace StudyForgeAI.Models;

public sealed class AiProviderOptions
{
    public const string SectionName = "AiProvider";

    public string BaseUrl { get; set; } = "https://api.openai.com/v1/";

    public string Model { get; set; } = "gpt-4.1-mini";

    public string ApiKey { get; set; } = string.Empty;

    public bool UseLocalGeneration { get; set; } = true;

    public int MaxPromptCharacters { get; set; } = 12000;
}
