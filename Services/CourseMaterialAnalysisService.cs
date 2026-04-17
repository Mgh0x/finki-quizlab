using System.Text.RegularExpressions;
using StudyForgeAI.Models;

namespace StudyForgeAI.Services;

public sealed partial class CourseMaterialAnalysisService : ICourseMaterialAnalysisService
{
    private static readonly HashSet<string> StopWords =
    [
        "the", "and", "for", "with", "that", "this", "from", "into", "have", "will", "your", "about",
        "which", "when", "where", "what", "their", "there", "been", "being", "through", "each", "using",
        "also", "than", "then", "they", "them", "such", "more", "most", "over", "under", "very", "only",
        "into", "onto", "because", "while", "between", "within", "after", "before", "should", "could",
        "would", "these", "those", "does", "did", "done", "you", "are", "was", "were", "has", "had",
        "its", "our", "can", "all", "any", "not", "may", "pdf", "page", "chapter", "document", "material",
        "ова", "оваа", "овие", "кој", "која", "како", "што", "или", "една", "еден", "едно", "може",
        "page", "pages", "slide", "slides", "copyright", "israel", "bnei", "brak", "baruch", "hirsch",
        "labs", "sela", "ltd", "www", "http", "https"
    ];

    private static readonly HashSet<string> GenericHeadings =
    [
        "mvc шаблон",
        "содржина",
        "asp.net core преглед",
        "asp net core преглед",
        "contents",
        "overview"
    ];

    public CourseMaterialProfile Analyze(string extractedText)
    {
        if (string.IsNullOrWhiteSpace(extractedText))
        {
            return new CourseMaterialProfile();
        }

        var normalized = extractedText.Trim();
        var documentLanguage = DetectLanguage(normalized);
        var lines = ExtractLines(normalized);
        var concepts = ExtractConcepts(lines).ToList();
        var topics = BuildTopics(concepts).ToList();
        var keyTerms = ExtractKeyTerms(normalized, concepts).ToList();

        var summary = concepts.Count > 0
            ? $"Detected {concepts.Count} teachable concepts with emphasis on {string.Join(", ", concepts.Take(3).Select(x => x.Title))}."
            : $"Detected a study document centered on {string.Join(", ", keyTerms.Take(5))}.";

        return new CourseMaterialProfile
        {
            Summary = summary,
            DocumentLanguage = documentLanguage,
            KeyTerms = keyTerms,
            Topics = topics,
            Concepts = concepts
        };
    }

    private static IReadOnlyCollection<string> ExtractLines(string text)
    {
        return text
            .Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => NormalizeLine(line))
            .Where(line => line.Length >= 5)
            .ToList();
    }

    private static IEnumerable<CourseConceptSection> ExtractConcepts(IReadOnlyCollection<string> lines)
    {
        var concepts = new List<CourseConceptSection>();
        string? currentHeading = null;

        foreach (var line in lines)
        {
            if (LooksLikeNoise(line))
            {
                continue;
            }

            if (IsLikelyHeading(line))
            {
                currentHeading = line;
                continue;
            }

            if (!IsLikelyFact(line))
            {
                continue;
            }

            var title = BuildConceptTitle(currentHeading, line);
            var fact = TrimSnippet(line);
            var contentType = DetectContentType(fact);
            var keywords = ExtractKeywordsFromText(fact).Take(5).ToList();

            concepts.Add(new CourseConceptSection
            {
                Title = title,
                ContentType = contentType,
                Fact = fact,
                Keywords = keywords
            });
        }

        return concepts
            .Where(concept => !LooksLikeNoise(concept.Title) && !LooksLikeNoise(concept.Fact))
            .DistinctBy(concept => $"{NormalizeForComparison(concept.Title)}::{NormalizeForComparison(concept.Fact)}")
            .Take(16)
            .ToList();
    }

    private static IEnumerable<CourseTopicSection> BuildTopics(IReadOnlyCollection<CourseConceptSection> concepts)
    {
        return concepts
            .GroupBy(concept => concept.Title, StringComparer.OrdinalIgnoreCase)
            .Select(group => new CourseTopicSection
            {
                Title = group.Key,
                ContentType = group.First().ContentType,
                Excerpt = group.First().Fact
            })
            .Take(8)
            .ToList();
    }

    private static IEnumerable<string> ExtractKeyTerms(string text, IReadOnlyCollection<CourseConceptSection> concepts)
    {
        var conceptTerms = concepts
            .SelectMany(concept => concept.Keywords)
            .ToList();

        var directTerms = ExtractKeywordsFromText(text);

        return conceptTerms
            .Concat(directTerms)
            .Where(term => term.Length >= 4 && !StopWords.Contains(term))
            .GroupBy(term => term, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key)
            .Take(12)
            .Select(group => group.Key)
            .ToList();
    }

    private static IEnumerable<string> ExtractKeywordsFromText(string text)
    {
        return WordRegex()
            .Matches(text.ToLowerInvariant())
            .Select(match => match.Value)
            .Where(word => word.Length >= 4 && !StopWords.Contains(word));
    }

    private static string DetectLanguage(string text)
    {
        var cyrillicCount = text.Count(character => character is >= '\u0400' and <= '\u04FF');
        var latinCount = text.Count(character => character is >= 'A' and <= 'Z' || character is >= 'a' and <= 'z');

        return cyrillicCount > latinCount / 3 ? "mk" : "en";
    }

    private static string NormalizeLine(string line)
    {
        var normalized = MultipleWhitespaceRegex().Replace(line, " ").Trim();
        normalized = normalized.Trim('-', '•', '▪', '◦', ' ');
        return normalized;
    }

    private static bool IsLikelyHeading(string line)
    {
        if (LooksLikeNoise(line))
        {
            return false;
        }

        var wordCount = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length;
        if (wordCount is 0 or > 7)
        {
            return false;
        }

        if (line.Contains("http://", StringComparison.OrdinalIgnoreCase) || line.Contains("https://", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return !line.EndsWith('.') && !line.EndsWith(';');
    }

    private static bool IsLikelyFact(string line)
    {
        if (line.Length < 18 || LooksLikeNoise(line))
        {
            return false;
        }

        var wordCount = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length;
        return wordCount >= 4;
    }

    private static bool LooksLikeNoise(string value)
    {
        var lower = value.ToLowerInvariant();
        return lower.Contains("copyright")
            || lower.Contains("baruch hirsch")
            || lower.Contains("bnei brak")
            || lower.Contains("israel")
            || lower.Contains("education labs")
            || lower.Contains("http://")
            || lower.Contains("https://")
            || DigitHeavyRegex().IsMatch(value)
            || value.Length > 220;
    }

    private static string BuildConceptTitle(string? currentHeading, string fact)
    {
        if (!string.IsNullOrWhiteSpace(currentHeading))
        {
            var normalizedHeading = currentHeading.Trim().ToLowerInvariant();
            if (!GenericHeadings.Contains(normalizedHeading))
            {
                return currentHeading.Trim();
            }
        }

        var keywords = ExtractKeywordsFromText(fact)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .ToArray();

        return keywords.Length == 0
            ? "Core concept"
            : string.Join(' ', keywords);
    }

    private static string DetectContentType(string excerpt)
    {
        var lower = excerpt.ToLowerInvariant();

        if (lower.Contains("defined as") || lower.Contains("refers to") || lower.Contains("is a ") || lower.Contains("е ") || lower.Contains("се однесува"))
        {
            return "Definition";
        }

        if (lower.Contains("difference") || lower.Contains("compared") || lower.Contains("versus") || lower.Contains("than") || lower.Contains("разлика"))
        {
            return "Comparison";
        }

        if (lower.Contains("step") || lower.Contains("process") || lower.Contains("life cycle") || lower.Contains("workflow") || lower.Contains("pipeline") || lower.Contains("чекор"))
        {
            return "Process";
        }

        if (lower.Contains("example") || lower.Contains("for instance") || lower.Contains("e.g.") || lower.Contains("пример"))
        {
            return "Example";
        }

        return "Concept";
    }

    private static string TrimSnippet(string value)
    {
        return value.Length <= 220 ? value : $"{value[..217].Trim()}...";
    }

    private static string NormalizeForComparison(string value)
    {
        var chars = value
            .Where(character => char.IsLetterOrDigit(character) || char.IsWhiteSpace(character))
            .Select(char.ToLowerInvariant)
            .ToArray();

        return string.Join(' ', new string(chars)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    [GeneratedRegex(@"(?:\d.*){6,}")]
    private static partial Regex DigitHeavyRegex();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex MultipleWhitespaceRegex();

    [GeneratedRegex(@"[\p{L}][\p{L}\-]{2,}")]
    private static partial Regex WordRegex();
}
