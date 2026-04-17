# FINKI QuizLab

FINKI QuizLab is a production-style ASP.NET Core MVC application that turns uploaded PDF documents into structured quiz sets. It uses a layered architecture, Entity Framework Core persistence, PDF text extraction, and an AI generation service that is ready for a real OpenAI-compatible provider.

## Stack

- ASP.NET Core MVC
- Entity Framework Core
- SQLite by default, SQL Server ready
- Bootstrap 5 with custom SaaS-style CSS
- PdfPig for PDF extraction
- OpenAI-compatible HTTP integration with grounded local fallback support

## Project Structure

- `Controllers/` MVC endpoints for dashboard, upload, quiz results, and history
- `Models/` domain entities and configuration models
- `ViewModels/` page-specific UI models
- `Services/AI/` quiz generation abstractions and implementation
- `Services/PDF/` PDF extraction abstraction and implementation
- `Services/` repository-oriented application service
- `Data/` EF Core DbContext and mappings
- `Views/` Razor pages and shared layout

## Current Environment Note

This machine currently has the `.NET 10` SDK/reference packs installed, so the project targets `net10.0` even though the requested target was `.NET 8`. The code structure is compatible with the requested architecture; switching to `net8.0` mainly requires the .NET 8 SDK/reference pack to be installed locally and then changing the target framework in `StudyForgeAI.csproj`.

## Running Locally

```powershell
dotnet build
dotnet run --no-launch-profile
```

Default local URL in no-launch-profile mode is typically:

- `http://localhost:5000`

Launch-profile URLs are defined in `Properties/launchSettings.json`.

## Database

SQLite is enabled by default:

- Database file: `App_Data/studyforge.db`

The app applies migrations automatically on startup.

If you need to add a new migration:

```powershell
dotnet dotnet-ef migrations add <MigrationName>
dotnet dotnet-ef database update
```

`dotnet-ef` is configured as a local tool in `dotnet-tools.json`.

## AI Configuration

Open `appsettings.json` and update the `AiProvider` section:

```json
"AiProvider": {
  "BaseUrl": "https://api.openai.com/v1/",
  "Model": "gpt-4.1-mini",
  "ApiKey": "YOUR_KEY",
  "UseLocalGeneration": true,
  "MaxPromptCharacters": 12000
}
```

If an API key is not configured, the application can still build source-grounded review questions locally from the extracted document text.

## Key Product Behaviors

- Validates PDF extension and size before extraction
- Normalizes extracted text before prompt generation
- Limits prompt size to avoid runaway requests
- Forces structured JSON output from the model
- Retries parsing when AI responses are malformed
- Stores uploaded document text and generated quiz sets for later review
- Supports quiz regeneration and plain-text export

## Future Extensions

- Authentication and user-specific workspaces
- Multi-document quiz generation
- Question banks and tagging
- PDF export
- Background job processing for large documents
- Rich analytics and usage tracking
