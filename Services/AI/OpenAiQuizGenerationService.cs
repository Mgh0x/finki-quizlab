using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using StudyForgeAI.Models;
using StudyForgeAI.Services;

namespace StudyForgeAI.Services.AI;

public sealed class OpenAiQuizGenerationService(
    HttpClient httpClient,
    IOptions<AiProviderOptions> options,
    ICourseMaterialAnalysisService courseMaterialAnalysisService,
    ILogger<OpenAiQuizGenerationService> logger) : IQuizGenerationService
{
    private static readonly string[] BannedPhrases =
    [
        "uploaded document",
        "uploaded text",
        "uploaded notes",
        "uploaded material",
        "provided material",
        "provided content",
        "course material",
        "lecture notes",
        "the correct option matches information stated",
        "excerpt",
        "source text",
        "copyright",
        "bnei brak",
        "baruch hirsch",
        "israel",
        "sela software"
    ];

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<IReadOnlyCollection<QuizQuestion>> GenerateQuizAsync(
        string extractedText,
        QuizGenerationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(extractedText))
        {
            throw new InvalidOperationException("Extracted text is required to generate a quiz.");
        }

        var configuredOptions = options.Value;
        var courseProfile = courseMaterialAnalysisService.Analyze(extractedText);
        var resolvedCourseMode = ResolveCourseMode(request.CourseMode, courseProfile, extractedText);
        var focusedSourcePack = BuildFocusedSourcePack(extractedText, courseProfile, configuredOptions.MaxPromptCharacters);
        var candidateTarget = Math.Min(Math.Max(request.QuestionCount + 4, request.QuestionCount), 14);
        var promptText = BuildPrompt(focusedSourcePack, request, courseProfile, resolvedCourseMode, candidateTarget);

        if (configuredOptions.UseLocalGeneration || string.IsNullOrWhiteSpace(configuredOptions.ApiKey))
        {
            logger.LogInformation("Using local quiz generation because API access is unavailable or local generation is enabled.");
            return BuildFallbackQuestions(courseProfile, focusedSourcePack, request, resolvedCourseMode);
        }

        httpClient.BaseAddress = new Uri(configuredOptions.BaseUrl);
        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", configuredOptions.ApiKey);

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var payload = new
            {
                model = configuredOptions.Model,
                temperature = 0.1,
                response_format = new { type = "json_object" },
                messages = new object[]
                {
                    new
                    {
                        role = "system",
                        content = "You generate quiz questions only from supplied content. Do not invent facts. Return strictly valid JSON."
                    },
                    new
                    {
                        role = "user",
                        content = promptText
                    }
                }
            };

            using var response = await httpClient.PostAsync(
                "chat/completions",
                new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
                cancellationToken);

            var rawResponse = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("AI provider returned {StatusCode}. Body: {Body}", response.StatusCode, rawResponse);
                continue;
            }

            var content = ExtractAssistantContent(rawResponse);
            if (TryParseQuestions(content, extractedText, request, courseProfile, resolvedCourseMode, out var parsedQuestions))
            {
                return parsedQuestions!;
            }

            logger.LogWarning("Quiz generation parsing failed on attempt {Attempt}. Raw content: {Content}", attempt, content);
        }

        logger.LogWarning("Falling back to local question generation after repeated AI response failures.");
        return BuildFallbackQuestions(courseProfile, focusedSourcePack, request, resolvedCourseMode);
    }

    private static string BuildPrompt(string focusedSourcePack, QuizGenerationRequest request, CourseMaterialProfile profile, string resolvedCourseMode, int candidateTarget)
    {
        var topicOutline = profile.Topics.Count == 0
            ? "No explicit headings detected. Infer structure carefully from the source text."
            : string.Join(Environment.NewLine, profile.Topics.Select((topic, index) =>
                $"{index + 1}. {topic.Title} [{topic.ContentType}] - {topic.Excerpt}"));

        var keyTerms = profile.KeyTerms.Count == 0
            ? "(none detected)"
            : string.Join(", ", profile.KeyTerms);

        var conceptBank = profile.Concepts.Count == 0
            ? "No structured concept bank detected."
            : string.Join(Environment.NewLine, profile.Concepts.Take(10).Select((concept, index) =>
                $"{index + 1}. {concept.Title} [{concept.ContentType}] - {concept.Fact}"));
        var strategyGuide = BuildStrategyGuide(resolvedCourseMode, profile.DocumentLanguage);

        return $@"You are an assessment author creating academically credible quiz questions from source material.
Only use the information that appears in the source text below.
Do not invent facts, terminology, examples, dates, or explanations.
If a fact cannot be supported directly from the source, do not use it.
Ignore publisher footers, addresses, copyright notices, repeated slide headers, and administrative text if they appear.
Write the questions in the same primary language as the source material unless the source itself is clearly bilingual.

Create {candidateTarget} candidate {request.QuestionType} questions at {request.Difficulty} difficulty.
Selected course mode: {resolvedCourseMode}

Quality requirements:
- Write each question in clear academic language.
- If the source language is not English, write in that language instead of translating technical ideas awkwardly.
- Cover different parts of the text where possible instead of repeating the same idea.
- Make the set diverse by mixing definitions, responsibilities, sequences, comparisons, and applied understanding when the source allows it.
- Avoid meta phrasing such as ""the text"", ""the document"", ""the uploaded file"", or ""the excerpt"".
- For multiple-choice questions, provide four plausible options with only one correct answer.
- Make distractors believable and topically related, not obviously wrong placeholders.
- Avoid copying long phrases from the source unless the question is about a precise definition.
- Explanations must briefly justify why the correct option is supported by the source, without referring to the source as a file or upload.
- Set ""correctAnswer"" to only one letter: A, B, C, or D.
- Keep difficulty and type values aligned with the request.
- Prioritize technical concepts, definitions, roles, workflows, comparisons, and framework behavior over names, addresses, institutions, or legal text.
- Each candidate must be backed by one short evidence snippet copied or closely paraphrased from the source pack.
- If two options could both be defended from the source pack, discard that question and generate a better one.
- Prefer high-discrimination questions where one option is clearly best supported.

Course mode guidance:
{strategyGuide}

Detected topic outline:
{topicOutline}

Detected key terms:
{keyTerms}

Detected concept bank:
{conceptBank}

Return strictly JSON using this schema:
{{
  ""questions"": [
    {{
      ""questionText"": ""string"",
      ""type"": ""string"",
      ""difficulty"": ""string"",
      ""optionA"": ""string"",
      ""optionB"": ""string"",
      ""optionC"": ""string"",
      ""optionD"": ""string"",
      ""correctAnswer"": ""string"",
      ""explanation"": ""string"",
      ""evidenceSnippet"": ""string"",
      ""sourceTopic"": ""string""
    }}
  ]
}}

Approved source pack:
{focusedSourcePack}";
    }

    private static string ExtractAssistantContent(string rawResponse)
    {
        using var document = JsonDocument.Parse(rawResponse);
        var content = document.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content");

        return content.ValueKind switch
        {
            JsonValueKind.String => content.GetString() ?? string.Empty,
            JsonValueKind.Array => string.Concat(content.EnumerateArray()
                .Where(x => x.TryGetProperty("type", out var type) && type.GetString() == "text")
                .Select(x => x.GetProperty("text").GetString())),
            _ => string.Empty
        };
    }

    private static bool TryParseQuestions(string rawContent, string extractedText, QuizGenerationRequest request, CourseMaterialProfile profile, string resolvedCourseMode, out IReadOnlyCollection<QuizQuestion>? parsedQuestions)
    {
        parsedQuestions = null;
        var evidenceCorpus = BuildEvidenceCorpus(extractedText, profile);

        var normalizedJson = ExtractJson(rawContent);
        if (string.IsNullOrWhiteSpace(normalizedJson))
        {
            return false;
        }

        QuizEnvelope? envelope = null;

        try
        {
            envelope = JsonSerializer.Deserialize<QuizEnvelope>(normalizedJson, SerializerOptions);
        }
        catch
        {
            try
            {
                var array = JsonSerializer.Deserialize<List<QuizQuestionDraft>>(normalizedJson, SerializerOptions);
                envelope = new QuizEnvelope { Questions = array ?? [] };
            }
            catch
            {
                return false;
            }
        }

        if (envelope?.Questions is null || envelope.Questions.Count == 0)
        {
            return false;
        }

        var questions = envelope.Questions
            .Select(draft => new ParsedCandidate(
                draft,
                NormalizeCorrectAnswer(draft.ToEntity(request))))
            .Where(candidate => IsValidQuestion(candidate.Question))
            .Where(candidate => !ContainsBannedPhrases(candidate.Question.QuestionText))
            .Where(candidate => !ContainsBannedPhrases(candidate.Question.Explanation))
            .Where(candidate => !LooksAdministrative(candidate.Question.QuestionText))
            .Where(candidate => HasQualityOptions(candidate.Question))
            .Where(candidate => HasMeaningfulQuestionStem(candidate.Question.QuestionText))
            .Where(candidate => MatchesCourseMode(candidate.Question, resolvedCourseMode))
            .Where(candidate => HasUsableEvidenceSnippet(candidate.Draft.EvidenceSnippet))
            .Where(candidate => HasStrongSourceTopic(candidate.Draft.SourceTopic, profile))
            .Select(candidate => new
            {
                Candidate = candidate,
                Evidence = EvaluateQuestionEvidence(candidate.Question, evidenceCorpus, profile, candidate.Draft.EvidenceSnippet, candidate.Draft.SourceTopic)
            })
            .Where(result => IsSourceGrounded(result.Evidence))
            .Where(result => HasSingleBestAnswerAdvantage(result.Candidate.Question, evidenceCorpus))
            .Select(result => ApplyEvidenceRefinement(result.Candidate.Question, result.Evidence, result.Candidate.Draft.SourceTopic))
            .Where(question => ScoreQuestion(question, profile, evidenceCorpus) >= 9)
            .DistinctBy(question => NormalizeForComparison(question.QuestionText))
            .Take(request.QuestionCount)
            .ToList();

        questions = SelectMostDiverseQuestions(questions, request.QuestionCount, profile);

        if (questions.Count < request.QuestionCount)
        {
            var fallbackQuestions = BuildFallbackQuestions(profile, BuildSyntheticSourceFromProfile(profile), request, resolvedCourseMode)
                .Where(fallback => questions.All(existing =>
                    NormalizeForComparison(existing.QuestionText) != NormalizeForComparison(fallback.QuestionText)))
                .Select(question => new
                {
                    Question = question,
                    Evidence = EvaluateQuestionEvidence(question, evidenceCorpus, profile, question.Explanation, string.Empty)
                })
                .Where(result => IsSourceGrounded(result.Evidence))
                .Where(result => HasSingleBestAnswerAdvantage(result.Question, evidenceCorpus))
                .Select(result => ApplyEvidenceRefinement(result.Question, result.Evidence, string.Empty))
                .ToList();

            questions.AddRange(fallbackQuestions);
            questions = SelectMostDiverseQuestions(questions, request.QuestionCount, profile);
        }

        if (questions.Count < request.QuestionCount)
        {
            return false;
        }

        parsedQuestions = questions.Take(request.QuestionCount).ToList();
        return true;
    }

    private static string ExtractJson(string rawContent)
    {
        if (string.IsNullOrWhiteSpace(rawContent))
        {
            return string.Empty;
        }

        var trimmed = rawContent.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var start = trimmed.IndexOf('\n');
            var end = trimmed.LastIndexOf("```", StringComparison.Ordinal);
            if (start >= 0 && end > start)
            {
                trimmed = trimmed[(start + 1)..end].Trim();
            }
        }

        var firstBrace = trimmed.IndexOf('{');
        var firstBracket = trimmed.IndexOf('[');
        var startIndex = firstBrace switch
        {
            -1 => firstBracket,
            _ when firstBracket == -1 => firstBrace,
            _ => Math.Min(firstBrace, firstBracket)
        };

        if (startIndex > 0)
        {
            trimmed = trimmed[startIndex..];
        }

        var lastBrace = trimmed.LastIndexOf('}');
        var lastBracket = trimmed.LastIndexOf(']');
        var endIndex = Math.Max(lastBrace, lastBracket);

        return endIndex > -1 ? trimmed[..(endIndex + 1)] : trimmed;
    }

    private static bool IsValidQuestion(QuizQuestion question)
    {
        if (string.IsNullOrWhiteSpace(question.QuestionText) ||
            string.IsNullOrWhiteSpace(question.CorrectAnswer) ||
            string.IsNullOrWhiteSpace(question.Explanation))
        {
            return false;
        }

        var requiresOptions = question.Type.Contains("multiple", StringComparison.OrdinalIgnoreCase);
        if (!requiresOptions)
        {
            return true;
        }

        if (!string.Equals(question.CorrectAnswer, "A", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(question.CorrectAnswer, "B", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(question.CorrectAnswer, "C", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(question.CorrectAnswer, "D", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return !string.IsNullOrWhiteSpace(question.OptionA)
            && !string.IsNullOrWhiteSpace(question.OptionB)
            && !string.IsNullOrWhiteSpace(question.OptionC)
            && !string.IsNullOrWhiteSpace(question.OptionD);
    }

    private static QuizQuestion NormalizeCorrectAnswer(QuizQuestion question)
    {
        if (!question.Type.Contains("multiple", StringComparison.OrdinalIgnoreCase))
        {
            return question;
        }

        var normalizedAnswer = question.CorrectAnswer.Trim();
        if (normalizedAnswer is "A" or "B" or "C" or "D")
        {
            return question;
        }

        var optionMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [question.OptionA ?? string.Empty] = "A",
            [question.OptionB ?? string.Empty] = "B",
            [question.OptionC ?? string.Empty] = "C",
            [question.OptionD ?? string.Empty] = "D"
        };

        if (optionMap.TryGetValue(normalizedAnswer, out var mapped))
        {
            question.CorrectAnswer = mapped;
            return question;
        }

        foreach (var option in optionMap)
        {
            if (!string.IsNullOrWhiteSpace(option.Key)
                && NormalizeForComparison(option.Key) == NormalizeForComparison(normalizedAnswer))
            {
                question.CorrectAnswer = option.Value;
                break;
            }
        }

        return question;
    }

    private static IReadOnlyCollection<QuizQuestion> BuildFallbackQuestions(CourseMaterialProfile profile, string extractedText, QuizGenerationRequest request, string resolvedCourseMode)
    {
        var isCyrillicSource = ContainsCyrillic(extractedText);
        var conceptCandidates = profile.Concepts.Count > 0
            ? profile.Concepts
                .Select(concept => new FallbackConcept(concept.Title, concept.Fact, concept.ContentType, concept.Keywords))
                .ToList()
            : BuildConceptCandidates(extractedText, profile);

        if (conceptCandidates.Count == 0)
        {
            conceptCandidates =
            [
                new FallbackConcept(
                    isCyrillicSource ? "Главен концепт" : "Core concept",
                    isCyrillicSource
                        ? "Материјалот не содржи доволно јасни концепти за подетален прашалник."
                        : "The material does not contain enough clear concepts for a more detailed quiz.",
                    "Concept",
                    [])
            ];
        }

        var selectedConcepts = SelectDiverseConcepts(conceptCandidates, request.QuestionCount);

        var questions = new List<QuizQuestion>();
        for (var index = 0; index < selectedConcepts.Count; index++)
        {
            var concept = selectedConcepts[index];
            var excerpt = concept.Fact;
            var title = concept.Title;
            var contentType = concept.ContentType;
            var options = BuildFallbackOptions(concept, conceptCandidates, index, isCyrillicSource);
            var correctIndex = options.FindIndex(x => string.Equals(x, excerpt, StringComparison.Ordinal));
            var correctAnswer = correctIndex switch
            {
                0 => "A",
                1 => "B",
                2 => "C",
                3 => "D",
                _ => "A"
            };

            questions.Add(new QuizQuestion
            {
                QuestionText = BuildFallbackQuestionStem(title, contentType, resolvedCourseMode, isCyrillicSource, index),
                Type = request.QuestionType,
                Difficulty = request.Difficulty,
                OptionA = options.ElementAtOrDefault(0),
                OptionB = options.ElementAtOrDefault(1),
                OptionC = options.ElementAtOrDefault(2),
                OptionD = options.ElementAtOrDefault(3),
                CorrectAnswer = correctAnswer,
                Explanation = BuildFallbackExplanation(title, excerpt, isCyrillicSource)
            });
        }

        return questions;
    }

    private static string BuildFallbackQuestionStem(string title, string contentType, string resolvedCourseMode, bool isCyrillicSource, int index)
    {
        if (isCyrillicSource)
        {
            if (string.Equals(resolvedCourseMode, "Request Lifecycle", StringComparison.OrdinalIgnoreCase))
            {
                return index % 2 == 0
                    ? $"Which stage of HTTP processing is most closely related to \"{title}\"?"
                    : $"At which point in the request pipeline does \"{title}\" become most relevant?";
            }

            if (string.Equals(resolvedCourseMode, "Architecture Mapping", StringComparison.OrdinalIgnoreCase))
            {
                return index % 2 == 0
                    ? $"Which MVC responsibility best matches \"{title}\"?"
                    : $"In the MVC flow, which component is most strongly associated with \"{title}\"?";
            }

            if (string.Equals(resolvedCourseMode, "State Management", StringComparison.OrdinalIgnoreCase))
            {
                return index % 2 == 0
                    ? $"Which statement best explains the state-management behavior related to \"{title}\"?"
                    : $"How is application state most accurately handled in the case of \"{title}\"?";
            }

            return contentType switch
            {
                "Definition" => index % 2 == 0
                    ? $"Which statement best explains the concept of \"{title}\"?"
                    : $"Which option most accurately defines \"{title}\"?",
                "Comparison" => index % 2 == 0
                    ? $"Which comparison about \"{title}\" is most accurate?"
                    : $"Which statement correctly distinguishes \"{title}\" from a related idea?",
                "Process" => index % 2 == 0
                    ? $"Which description best represents the process connected to \"{title}\"?"
                    : $"Which sequence most accurately matches how \"{title}\" works?",
                "Example" => index % 2 == 0
                    ? $"Which example is most closely associated with \"{title}\"?"
                    : $"Which option reflects the example used for \"{title}\"?",
                _ => index % 2 == 0
                    ? $"Which statement best describes the concept of \"{title}\"?"
                    : $"Which option most accurately captures the role of \"{title}\"?"
            };
        }

        return contentType switch
        {
            _ when string.Equals(resolvedCourseMode, "Request Lifecycle", StringComparison.OrdinalIgnoreCase)
                => index % 2 == 0
                    ? $"Which stage of request processing is most closely associated with \"{title}\"?"
                    : $"At which point in the HTTP pipeline does \"{title}\" become most relevant?",
            _ when string.Equals(resolvedCourseMode, "Architecture Mapping", StringComparison.OrdinalIgnoreCase)
                => index % 2 == 0
                    ? $"Which MVC responsibility best matches \"{title}\"?"
                    : $"In an MVC application, which component is most directly responsible for \"{title}\"?",
            _ when string.Equals(resolvedCourseMode, "State Management", StringComparison.OrdinalIgnoreCase)
                => index % 2 == 0
                    ? $"Which statement best explains the state-management behavior related to \"{title}\"?"
                    : $"How is application state most accurately handled in the case of \"{title}\"?",
            "Definition" => index % 2 == 0
                ? $"Which option best captures the meaning of \"{title}\"?"
                : $"Which definition of \"{title}\" is most accurate?",
            "Comparison" => index % 2 == 0
                ? $"Which comparison about \"{title}\" is supported by the material?"
                : $"Which statement correctly distinguishes \"{title}\" from a related concept?",
            "Process" => index % 2 == 0
                ? $"Which option best reflects the sequence described for \"{title}\"?"
                : $"Which sequence most accurately matches how \"{title}\" operates?",
            "Example" => index % 2 == 0
                ? $"Which example is associated with \"{title}\"?"
                : $"Which option reflects the example used to explain \"{title}\"?",
            _ => index % 2 == 0
                ? $"Which statement about \"{title}\" is best supported by the material?"
                : $"Which option most accurately captures the role of \"{title}\"?"
        };
    }

    private static List<string> BuildFallbackOptions(
        FallbackConcept concept,
        IReadOnlyCollection<FallbackConcept> conceptPool,
        int seed,
        bool isCyrillicSource)
    {
        var distractors = conceptPool
            .Where(candidate => !string.Equals(candidate.Fact, concept.Fact, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(candidate => candidate.ContentType == concept.ContentType ? 1 : 0)
            .ThenByDescending(candidate => candidate.Keywords.Intersect(concept.Keywords, StringComparer.OrdinalIgnoreCase).Count())
            .ThenBy(candidate => Math.Abs(candidate.Fact.Length - concept.Fact.Length))
            .Select(candidate => candidate.Fact)
            .Where(option => !LooksAdministrative(option))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(3)
            .ToList();

        while (distractors.Count < 3)
        {
            distractors.Add(BuildSyntheticDistractor(concept, distractors.Count, isCyrillicSource));
        }

        var options = new List<string>(4)
        {
            concept.Fact,
            distractors[0],
            distractors[1],
            distractors[2]
        };

        var rotation = seed % 4;
        return options.Skip(rotation).Concat(options.Take(rotation)).ToList();
    }

    private static string BuildFallbackExplanation(string title, string excerpt, bool isCyrillicSource)
    {
        var summary = excerpt.Length > 140
            ? $"{excerpt[..140].Trim()}..."
            : excerpt.Trim();

        if (isCyrillicSource)
        {
            return $"The correct answer is supported because the section on \"{title}\" directly points to this idea: {summary}";
        }

        return $"The correct answer is supported because the section on \"{title}\" directly points to this idea: {summary}";
    }

    private static string BuildFocusedSourcePack(string extractedText, CourseMaterialProfile profile, int maxPromptCharacters)
    {
        var evidenceSegments = SplitIntoEvidenceSegments(extractedText).ToList();
        var prioritizedSegments = evidenceSegments
            .OrderByDescending(segment => MatchPriority(segment, profile))
            .ThenByDescending(segment => segment.Length is >= 55 and <= 200 ? 2 : 0)
            .ThenByDescending(segment => segment.Length)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var builder = new StringBuilder();
        var used = 0;
        var sectionIndex = 1;

        foreach (var segment in prioritizedSegments)
        {
            var title = ResolveSegmentTopic(segment, profile);
            var line = $"[{sectionIndex:00}] {title}: {segment}";
            if (used + line.Length > maxPromptCharacters)
            {
                break;
            }

            builder.AppendLine(line);
            used += line.Length + Environment.NewLine.Length;
            sectionIndex++;
        }

        if (builder.Length == 0)
        {
            builder.Append(extractedText[..Math.Min(extractedText.Length, maxPromptCharacters)]);
        }

        return builder.ToString().Trim();
    }

    private static int MatchPriority(string segment, CourseMaterialProfile profile)
    {
        var normalizedSegment = NormalizeForComparison(segment);
        var score = 0;

        score += profile.KeyTerms.Count(term => normalizedSegment.Contains(NormalizeForComparison(term), StringComparison.Ordinal)) * 2;
        score += profile.Concepts.Count(concept =>
            normalizedSegment.Contains(NormalizeForComparison(concept.Title), StringComparison.Ordinal)
            || normalizedSegment.Contains(NormalizeForComparison(concept.Fact[..Math.Min(36, concept.Fact.Length)]), StringComparison.Ordinal));
        score += profile.Topics.Count(topic => normalizedSegment.Contains(NormalizeForComparison(topic.Title), StringComparison.Ordinal));

        if (segment.Contains(':') || segment.Contains(" is ", StringComparison.OrdinalIgnoreCase) || segment.Contains(" refers to ", StringComparison.OrdinalIgnoreCase))
        {
            score += 2;
        }

        if (segment.Contains("difference", StringComparison.OrdinalIgnoreCase)
            || segment.Contains("because", StringComparison.OrdinalIgnoreCase)
            || segment.Contains("therefore", StringComparison.OrdinalIgnoreCase)
            || segment.Contains("workflow", StringComparison.OrdinalIgnoreCase)
            || segment.Contains("pipeline", StringComparison.OrdinalIgnoreCase))
        {
            score += 2;
        }

        return score;
    }

    private static string ResolveSegmentTopic(string segment, CourseMaterialProfile profile)
    {
        var normalizedSegment = NormalizeForComparison(segment);
        var matchingConcept = profile.Concepts.FirstOrDefault(concept =>
            normalizedSegment.Contains(NormalizeForComparison(concept.Title), StringComparison.Ordinal));

        if (matchingConcept is not null)
        {
            return matchingConcept.Title;
        }

        var matchingTopic = profile.Topics.FirstOrDefault(topic =>
            normalizedSegment.Contains(NormalizeForComparison(topic.Title), StringComparison.Ordinal));

        if (matchingTopic is not null)
        {
            return matchingTopic.Title;
        }

        var terms = ExtractRelevantTerms(segment).Take(4).ToList();
        return terms.Count == 0 ? "Core topic" : string.Join(' ', terms);
    }

    private static List<string> BuildEvidenceCorpus(string extractedText, CourseMaterialProfile profile)
    {
        var segments = SplitIntoEvidenceSegments(extractedText)
            .Concat(profile.Concepts.Select(concept => concept.Fact))
            .Concat(profile.Topics.Select(topic => topic.Excerpt))
            .Where(segment => !string.IsNullOrWhiteSpace(segment))
            .Where(segment => !LooksAdministrative(segment))
            .Select(segment => segment.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(220)
            .ToList();

        return segments;
    }

    private static IEnumerable<string> SplitIntoEvidenceSegments(string extractedText)
    {
        return extractedText
            .Split(["\r\n", "\n", ". ", "? ", "! ", "; "], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(segment => segment.Trim())
            .Where(segment => segment.Length is >= 30 and <= 320)
            .Where(segment => !LooksAdministrative(segment));
    }

    private static QuestionEvidence EvaluateQuestionEvidence(
        QuizQuestion question,
        IReadOnlyCollection<string> evidenceCorpus,
        CourseMaterialProfile profile,
        string? evidenceSnippet,
        string? sourceTopic)
    {
        var relevantTerms = ExtractRelevantTerms(question.QuestionText)
            .Concat(ExtractRelevantTerms(GetCorrectOptionText(question)))
            .Concat(ExtractRelevantTerms(evidenceSnippet ?? string.Empty))
            .Concat(ExtractRelevantTerms(sourceTopic ?? string.Empty))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var bestSupport = evidenceCorpus
            .Select(segment => new
            {
                Segment = segment,
                Score = ScoreEvidenceSupport(segment, question, relevantTerms, profile, evidenceSnippet, sourceTopic)
            })
            .OrderByDescending(result => result.Score)
            .FirstOrDefault();

        var distractorScores = GetDistractorOptions(question)
            .Select(option => ScoreDistractorSupport(option, evidenceCorpus))
            .ToList();

        var overlappingConcepts = profile.Concepts.Count(concept =>
            relevantTerms.Any(term =>
                NormalizeForComparison(concept.Title).Contains(term, StringComparison.Ordinal)
                || NormalizeForComparison(concept.Fact).Contains(term, StringComparison.Ordinal)));

        return new QuestionEvidence(
            bestSupport?.Segment ?? string.Empty,
            bestSupport?.Score ?? 0,
            distractorScores,
            relevantTerms.Count,
            overlappingConcepts);
    }

    private static int ScoreEvidenceSupport(
        string evidenceSegment,
        QuizQuestion question,
        IReadOnlyCollection<string> relevantTerms,
        CourseMaterialProfile profile,
        string? evidenceSnippet,
        string? sourceTopic)
    {
        var normalizedSegment = NormalizeForComparison(evidenceSegment);
        var normalizedQuestion = NormalizeForComparison(question.QuestionText);
        var normalizedCorrectOption = NormalizeForComparison(GetCorrectOptionText(question));
        var normalizedSnippet = NormalizeForComparison(evidenceSnippet ?? string.Empty);
        var normalizedTopic = NormalizeForComparison(sourceTopic ?? string.Empty);
        var overlapCount = relevantTerms.Count(term => normalizedSegment.Contains(term, StringComparison.Ordinal));
        var score = overlapCount * 2;

        if (!string.IsNullOrWhiteSpace(normalizedCorrectOption) && normalizedSegment.Contains(normalizedCorrectOption, StringComparison.Ordinal))
        {
            score += 4;
        }

        if (!string.IsNullOrWhiteSpace(normalizedSnippet)
            && (normalizedSegment.Contains(normalizedSnippet, StringComparison.Ordinal)
                || normalizedSnippet.Contains(normalizedSegment, StringComparison.Ordinal)))
        {
            score += 4;
        }

        if (!string.IsNullOrWhiteSpace(normalizedTopic) && normalizedSegment.Contains(normalizedTopic, StringComparison.Ordinal))
        {
            score += 2;
        }

        var questionTerms = ExtractRelevantTerms(question.QuestionText);
        if (questionTerms.Count(term => normalizedSegment.Contains(term, StringComparison.Ordinal)) >= 2)
        {
            score += 2;
        }

        if (profile.KeyTerms.Any(term => normalizedSegment.Contains(NormalizeForComparison(term), StringComparison.Ordinal)))
        {
            score++;
        }

        if (profile.Concepts.Any(concept =>
                normalizedSegment.Contains(NormalizeForComparison(concept.Title), StringComparison.Ordinal)
                || NormalizeForComparison(concept.Fact).Contains(normalizedCorrectOption, StringComparison.Ordinal)))
        {
            score++;
        }

        if (normalizedQuestion.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Count(token => normalizedSegment.Contains(token, StringComparison.Ordinal)) >= 3)
        {
            score++;
        }

        return score;
    }

    private static int ScoreDistractorSupport(string distractor, IReadOnlyCollection<string> evidenceCorpus)
    {
        var normalizedDistractor = NormalizeForComparison(distractor);
        if (string.IsNullOrWhiteSpace(normalizedDistractor))
        {
            return 0;
        }

        return evidenceCorpus
            .Select(segment => NormalizeForComparison(segment))
            .DefaultIfEmpty(string.Empty)
            .Max(segment =>
            {
                var tokenMatches = ExtractRelevantTerms(distractor).Count(term => segment.Contains(term, StringComparison.Ordinal));
                var directPhraseMatch = segment.Contains(normalizedDistractor, StringComparison.Ordinal) ? 3 : 0;
                return tokenMatches + directPhraseMatch;
            });
    }

    private static bool IsSourceGrounded(QuestionEvidence evidence)
    {
        if (evidence.BestSupportScore < 8)
        {
            return false;
        }

        if (evidence.RelevantTermCount < 2)
        {
            return false;
        }

        var strongestDistractor = evidence.DistractorSupportScores.DefaultIfEmpty(0).Max();
        if (evidence.OverlappingConcepts == 0)
        {
            return false;
        }

        return evidence.BestSupportScore >= strongestDistractor + 3;
    }

    private static QuizQuestion ApplyEvidenceRefinement(QuizQuestion question, QuestionEvidence evidence, string? sourceTopic)
    {
        if (string.IsNullOrWhiteSpace(evidence.BestEvidenceSegment))
        {
            return question;
        }

        var summary = evidence.BestEvidenceSegment.Length > 180
            ? $"{evidence.BestEvidenceSegment[..177].Trim()}..."
            : evidence.BestEvidenceSegment.Trim();

        var topicPrefix = string.IsNullOrWhiteSpace(sourceTopic) ? string.Empty : $"{sourceTopic.Trim()} is relevant here because ";
        question.Explanation = $"{topicPrefix}the correct answer matches the supported idea that {summary}";
        return question;
    }

    private static string GetCorrectOptionText(QuizQuestion question)
    {
        return question.CorrectAnswer.ToUpperInvariant() switch
        {
            "A" => question.OptionA ?? string.Empty,
            "B" => question.OptionB ?? string.Empty,
            "C" => question.OptionC ?? string.Empty,
            "D" => question.OptionD ?? string.Empty,
            _ => string.Empty
        };
    }

    private static IReadOnlyCollection<string> GetDistractorOptions(QuizQuestion question)
    {
        var optionMap = new Dictionary<string, string?>
        {
            ["A"] = question.OptionA,
            ["B"] = question.OptionB,
            ["C"] = question.OptionC,
            ["D"] = question.OptionD
        };

        return optionMap
            .Where(option => !string.Equals(option.Key, question.CorrectAnswer, StringComparison.OrdinalIgnoreCase))
            .Select(option => option.Value)
            .Where(option => !string.IsNullOrWhiteSpace(option))
            .Select(option => option!)
            .ToList();
    }

    private static bool HasUsableEvidenceSnippet(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var normalized = NormalizeForComparison(value);
        return normalized.Length >= 18 && !LooksAdministrative(value);
    }

    private static bool HasStrongSourceTopic(string? sourceTopic, CourseMaterialProfile profile)
    {
        if (string.IsNullOrWhiteSpace(sourceTopic))
        {
            return false;
        }

        var normalizedTopic = NormalizeForComparison(sourceTopic);
        return profile.Topics.Any(topic => NormalizeForComparison(topic.Title).Contains(normalizedTopic, StringComparison.Ordinal)
                || normalizedTopic.Contains(NormalizeForComparison(topic.Title), StringComparison.Ordinal))
            || profile.Concepts.Any(concept => NormalizeForComparison(concept.Title).Contains(normalizedTopic, StringComparison.Ordinal)
                || normalizedTopic.Contains(NormalizeForComparison(concept.Title), StringComparison.Ordinal));
    }

    private static bool HasSingleBestAnswerAdvantage(QuizQuestion question, IReadOnlyCollection<string> evidenceCorpus)
    {
        var correctScore = ScoreDistractorSupport(GetCorrectOptionText(question), evidenceCorpus);
        var strongestDistractor = GetDistractorOptions(question)
            .Select(option => ScoreDistractorSupport(option, evidenceCorpus))
            .DefaultIfEmpty(0)
            .Max();

        return correctScore >= strongestDistractor + 2;
    }

    private static IReadOnlyCollection<string> ExtractRelevantTerms(string value)
    {
        var stopWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "which", "what", "when", "where", "why", "best", "most", "does", "this", "that", "from", "with",
            "into", "about", "under", "after", "before", "during", "their", "there", "would", "could", "should",
            "option", "statement", "following", "correct", "answer", "according", "material", "supported",
            "because", "question", "value", "method", "class", "using"
        };

        return NormalizeForComparison(value)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(token => token.Length >= 4)
            .Where(token => !stopWords.Contains(token))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .ToList();
    }

    private static bool ContainsBannedPhrases(string value)
    {
        return BannedPhrases.Any(phrase => value.Contains(phrase, StringComparison.OrdinalIgnoreCase));
    }

    private static bool LooksAdministrative(string value)
    {
        var lower = value.ToLowerInvariant();
        if (lower.Contains("copyright")
            || lower.Contains("israel")
            || lower.Contains("bnei brak")
            || lower.Contains("baruch hirsch")
            || lower.Contains("labs ltd"))
        {
            return true;
        }

        return value.Count(char.IsDigit) >= 5;
    }

    private static bool HasQualityOptions(QuizQuestion question)
    {
        if (!question.Type.Contains("multiple", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var options = new[] { question.OptionA, question.OptionB, question.OptionC, question.OptionD }
            .Where(option => !string.IsNullOrWhiteSpace(option))
            .Select(option => option!.Trim())
            .ToList();

        if (options.Count != 4)
        {
            return false;
        }

        var distinctNormalizedOptions = options
            .Select(NormalizeForComparison)
            .Distinct(StringComparer.Ordinal)
            .Count();

        if (distinctNormalizedOptions < 4)
        {
            return false;
        }

        return options.All(option => option.Length >= 8 && !LooksAdministrative(option));
    }

    private static bool HasMeaningfulQuestionStem(string questionText)
    {
        var normalized = NormalizeForComparison(questionText);
        return normalized.Length >= 18
            && !normalized.StartsWith("which statement best summarizes")
            && !normalized.StartsWith("which statement about core")
            && !questionText.Contains("\"", StringComparison.Ordinal)
            && !questionText.Contains("“", StringComparison.Ordinal)
            && !questionText.Contains("„", StringComparison.Ordinal);
    }

    private static bool MatchesCourseMode(QuizQuestion question, string resolvedCourseMode)
    {
        var normalized = NormalizeForComparison(question.QuestionText);
        return resolvedCourseMode switch
        {
            "Request Lifecycle" => normalized.Contains("request")
                || normalized.Contains("route")
                || normalized.Contains("http")
                || normalized.Contains("pipeline")
                || normalized.Contains("controller"),
            "Architecture Mapping" => normalized.Contains("mvc")
                || normalized.Contains("controller")
                || normalized.Contains("view")
                || normalized.Contains("model")
                || normalized.Contains("routing"),
            "State Management" => normalized.Contains("state")
                || normalized.Contains("session")
                || normalized.Contains("cookie")
                || normalized.Contains("tempdata")
                || normalized.Contains("viewstate"),
            _ => true
        };
    }

    private static int ScoreQuestion(QuizQuestion question, CourseMaterialProfile profile, IReadOnlyCollection<string>? evidenceCorpus = null)
    {
        var score = 0;
        if (question.QuestionText.Length >= 24) score++;
        if (!LooksAdministrative(question.QuestionText)) score++;
        if (question.Explanation.Length >= 25) score++;
        if (question.QuestionText.Contains("?", StringComparison.Ordinal)) score++;

        var normalizedQuestion = NormalizeForComparison(question.QuestionText);
        var normalizedExplanation = NormalizeForComparison(question.Explanation);
        var conceptMatches = profile.Concepts.Count(concept =>
            normalizedQuestion.Contains(NormalizeForComparison(concept.Title))
            || normalizedExplanation.Contains(NormalizeForComparison(concept.Title))
            || normalizedExplanation.Contains(NormalizeForComparison(concept.Fact[..Math.Min(40, concept.Fact.Length)])));

        if (conceptMatches > 0) score += 2;

        var keyTermMatches = profile.KeyTerms.Count(term =>
            normalizedQuestion.Contains(NormalizeForComparison(term))
            || normalizedExplanation.Contains(NormalizeForComparison(term)));

        if (keyTermMatches >= 1) score++;
        if (question.Explanation.Contains("because", StringComparison.OrdinalIgnoreCase)
            || question.Explanation.Contains("since", StringComparison.OrdinalIgnoreCase))
        {
            score++;
        }
        if (HasQualityOptions(question)) score++;
        if (HasSingleBestAnswerAdvantage(question, evidenceCorpus ?? [])) score += 2;

        if (evidenceCorpus is { Count: > 0 })
        {
            var evidence = EvaluateQuestionEvidence(question, evidenceCorpus, profile, question.Explanation, string.Empty);
            if (IsSourceGrounded(evidence))
            {
                score += 3;
            }

            score += Math.Min(3, evidence.BestSupportScore / 3);
        }

        return score;
    }

    private static List<QuizQuestion> SelectMostDiverseQuestions(
        IReadOnlyCollection<QuizQuestion> questions,
        int requiredCount,
        CourseMaterialProfile profile)
    {
        var selected = new List<QuizQuestion>();
        var evidenceCorpus = BuildEvidenceCorpus(BuildSyntheticSourceFromProfile(profile), profile);
        var remaining = questions
            .OrderByDescending(question => ScoreQuestion(question, profile, evidenceCorpus))
            .ToList();

        while (selected.Count < requiredCount && remaining.Count > 0)
        {
            var next = remaining
                .OrderByDescending(question => DiversityBonus(question, selected))
                .ThenByDescending(question => ScoreQuestion(question, profile, evidenceCorpus))
                .First();

            selected.Add(next);
            remaining.Remove(next);
        }

        return selected;
    }

    private static int DiversityBonus(QuizQuestion candidate, IReadOnlyCollection<QuizQuestion> selected)
    {
        if (selected.Count == 0)
        {
            return 3;
        }

        var candidateStem = ExtractStemSignature(candidate.QuestionText);
        var bonus = selected.All(question => ExtractStemSignature(question.QuestionText) != candidateStem) ? 2 : 0;
        bonus += selected.All(question => NormalizeForComparison(question.QuestionText) != NormalizeForComparison(candidate.QuestionText)) ? 1 : 0;
        return bonus;
    }

    private static string ExtractStemSignature(string questionText)
    {
        var normalized = NormalizeForComparison(questionText);
        var words = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return string.Join(' ', words.Take(Math.Min(4, words.Length)));
    }

    private static string NormalizeForComparison(string value)
    {
        var builder = new StringBuilder(value.Length);

        foreach (var character in value)
        {
            if (char.IsLetterOrDigit(character) || char.IsWhiteSpace(character))
            {
                builder.Append(char.ToLowerInvariant(character));
            }
        }

        return string.Join(' ', builder.ToString()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    private static bool ContainsCyrillic(string value)
    {
        return value.Any(character => character is >= '\u0400' and <= '\u04FF');
    }

    private static string ResolveCourseMode(string requestedCourseMode, CourseMaterialProfile profile, string extractedText)
    {
        if (!string.Equals(requestedCourseMode, "Auto", StringComparison.OrdinalIgnoreCase))
        {
            return requestedCourseMode;
        }

        var combined = $"{profile.Summary} {string.Join(' ', profile.KeyTerms)} {extractedText[..Math.Min(extractedText.Length, 2500)]}";
        if (ContainsAny(combined, ["session", "cookie", "tempdata", "viewstate", "state"]))
        {
            return "State Management";
        }

        if (ContainsAny(combined, ["middleware", "pipeline", "request", "response", "routing", "action"]))
        {
            return "Request Lifecycle";
        }

        if (ContainsAny(combined, ["controller", "view", "model", "mvc", "razor"]))
        {
            return "Architecture Mapping";
        }

        return "Concept Mastery";
    }

    private static bool ContainsAny(string value, IEnumerable<string> patterns)
    {
        return patterns.Any(pattern => value.Contains(pattern, StringComparison.OrdinalIgnoreCase));
    }

    private static string BuildStrategyGuide(string resolvedCourseMode, string documentLanguage)
    {
        var isMacedonian = string.Equals(documentLanguage, "mk", StringComparison.OrdinalIgnoreCase);

        return resolvedCourseMode switch
        {
            "Exam Preparation" => isMacedonian
                ? "- Прашањата нека личат на испитни.\n- Барај прецизни разлики, улоги и последици.\n- Не користи премногу очигледни неточни одговори."
                : "- Make questions feel exam-like.\n- Focus on precise differences, roles, and consequences.\n- Avoid distractors that are obviously false.",
            "Request Lifecycle" => isMacedonian
                ? "- Фокус на routing, middleware, controller selection, action execution и response generation.\n- Користи прашања за редослед, улога и зависност меѓу чекори."
                : "- Focus on routing, middleware, controller selection, action execution, and response generation.\n- Prefer sequence, responsibility, and dependency questions.",
            "Architecture Mapping" => isMacedonian
                ? "- Фокус на одговорности на Model, View, Controller и нивната интеракција.\n- Прашањата нека проверуваат која компонента што прави."
                : "- Focus on Model, View, and Controller responsibilities and interactions.\n- Prefer questions that test which layer does what.",
            "State Management" => isMacedonian
                ? "- Фокус на Session, Cookies, TempData, persistence и lifecycle.\n- Прашањата нека споредуваат каде и колку долго се чуваат податоци."
                : "- Focus on Session, Cookies, TempData, persistence, and lifecycle.\n- Prefer comparison questions about where and how long data is stored.",
            _ => isMacedonian
                ? "- Избери најважни концепти од материјалот.\n- Вклучи дефиниции, улоги, чекори и споредби.\n- Избегнувај тривијални детали."
                : "- Select the most important concepts from the material.\n- Include definitions, responsibilities, steps, and comparisons.\n- Avoid trivial details."
        };
    }

    private static List<FallbackConcept> BuildConceptCandidates(string extractedText, CourseMaterialProfile profile)
    {
        var concepts = new List<FallbackConcept>();
        var lines = extractedText
            .Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length >= 8)
            .ToList();

        string? currentHeading = null;

        foreach (var line in lines)
        {
            if (LooksAdministrative(line))
            {
                continue;
            }

            if (IsLikelyHeading(line))
            {
                currentHeading = line.Replace("- ", string.Empty).Trim();
                continue;
            }

            if (line.StartsWith("- ", StringComparison.Ordinal))
            {
                var fact = line[2..].Trim();
                if (!LooksAdministrative(fact) && fact.Length >= 18)
                {
                    var effectiveTitle = string.IsNullOrWhiteSpace(currentHeading) || IsGenericHeading(currentHeading)
                        ? BuildShortTitle(fact)
                        : currentHeading;

            concepts.Add(new FallbackConcept(
                effectiveTitle,
                TrimForOption(fact),
                DetectConceptType(fact),
                ExtractKeywordsForFallback(fact)));
        }
            }
        }

        if (concepts.Count == 0)
        {
            concepts.AddRange(profile.Concepts
                .Select(concept => new FallbackConcept(concept.Title, concept.Fact, concept.ContentType, concept.Keywords)));
        }

        if (concepts.Count == 0)
        {
            concepts.AddRange(profile.Topics
                .Where(topic => !LooksAdministrative(topic.Title) && !LooksAdministrative(topic.Excerpt))
                .Select(topic => new FallbackConcept(topic.Title, topic.Excerpt, topic.ContentType, [])));
        }

        return concepts
            .Where(concept => !string.IsNullOrWhiteSpace(concept.Title) && !string.IsNullOrWhiteSpace(concept.Fact))
            .DistinctBy(concept => $"{NormalizeForComparison(concept.Title)}::{NormalizeForComparison(concept.Fact)}")
            .Take(12)
            .ToList();
    }

    private static List<FallbackConcept> SelectDiverseConcepts(IReadOnlyCollection<FallbackConcept> concepts, int count)
    {
        var selected = new List<FallbackConcept>();
        var conceptList = concepts.ToList();
        var remaining = conceptList.ToList();

        while (selected.Count < count && remaining.Count > 0)
        {
            var next = remaining
                .OrderByDescending(candidate => selected.All(existing => existing.ContentType != candidate.ContentType) ? 2 : 0)
                .ThenByDescending(candidate => candidate.Keywords.Count)
                .ThenByDescending(candidate => candidate.Fact.Length >= 40 ? 1 : 0)
                .First();

            selected.Add(next);
            remaining.Remove(next);
        }

        while (selected.Count < count && conceptList.Count > 0)
        {
            selected.Add(conceptList[selected.Count % conceptList.Count]);
        }

        return selected;
    }

    private static bool IsLikelyHeading(string line)
    {
        if (line.StartsWith("- ", StringComparison.Ordinal) || line.Length > 80)
        {
            return false;
        }

        if (line.Contains("http://", StringComparison.OrdinalIgnoreCase) || line.Contains("https://", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var wordCount = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Length;
        return wordCount <= 8;
    }

    private static string BuildShortTitle(string fact)
    {
        var words = fact.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(word => word.Length > 2)
            .Take(5);
        return string.Join(' ', words);
    }

    private static IReadOnlyCollection<string> ExtractKeywordsForFallback(string fact)
    {
        return fact.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(token => token.Trim(',', '.', ';', ':', '"', '\'', '“', '”', '„', '!')
                .ToLowerInvariant())
            .Where(token => token.Length >= 4 && token.All(character => char.IsLetter(character)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .ToList();
    }

    private static string BuildSyntheticDistractor(FallbackConcept concept, int variantIndex, bool isCyrillicSource)
    {
        if (isCyrillicSource)
        {
            return variantIndex switch
            {
                0 => $"This option sounds related to \"{concept.Title}\" but is not directly supported by the material.",
                1 => $"This answer blends a nearby concept with \"{concept.Title}\" without clear support in the material.",
                _ => $"This is a plausible but inaccurate interpretation of the concept \"{concept.Title}\"."
            };
        }

        return variantIndex switch
        {
            0 => $"This option sounds related to \"{concept.Title}\" but is not directly supported by the material.",
            1 => $"This answer blends a nearby concept with \"{concept.Title}\" without clear support in the material.",
            _ => $"This is a plausible but inaccurate interpretation of the concept \"{concept.Title}\"."
        };
    }

    private static string BuildSyntheticSourceFromProfile(CourseMaterialProfile profile)
    {
        var builder = new StringBuilder();

        foreach (var concept in profile.Concepts.Take(12))
        {
            builder.Append("- ");
            builder.Append(concept.Title);
            builder.Append(": ");
            builder.AppendLine(concept.Fact);
        }

        if (builder.Length == 0)
        {
            foreach (var topic in profile.Topics.Take(8))
            {
                builder.Append("- ");
                builder.Append(topic.Title);
                builder.Append(": ");
                builder.AppendLine(topic.Excerpt);
            }
        }

        if (builder.Length == 0)
        {
            builder.AppendLine("- Core concept: the material contains a limited number of directly extractable study points.");
        }

        return builder.ToString();
    }

    private static bool IsGenericHeading(string heading)
    {
        var lower = heading.ToLowerInvariant();
        return lower is "mvc шаблон" or "содржина" or "asp.net core преглед"
            || lower.Contains("mvc шаблон")
            || lower.Contains("содржина")
            || lower.Contains("asp.net core преглед");
    }

    private static string TrimForOption(string fact)
    {
        return fact.Length <= 220 ? fact : $"{fact[..217].Trim()}...";
    }

    private static string DetectConceptType(string fact)
    {
        var lower = fact.ToLowerInvariant();
        if (lower.Contains("е ") || lower.Contains("is ") || lower.Contains("refers to"))
        {
            return "Definition";
        }

        if (lower.Contains("difference") || lower.Contains("разлика") || lower.Contains("compared") || lower.Contains("според"))
        {
            return "Comparison";
        }

        if (lower.Contains("чекор") || lower.Contains("step") || lower.Contains("process") || lower.Contains("pipeline"))
        {
            return "Process";
        }

        if (lower.Contains("пример") || lower.Contains("example"))
        {
            return "Example";
        }

        return "Concept";
    }

    private sealed record FallbackConcept(string Title, string Fact, string ContentType, IReadOnlyCollection<string> Keywords);
    private sealed record ParsedCandidate(QuizQuestionDraft Draft, QuizQuestion Question);
    private sealed record QuestionEvidence(
        string BestEvidenceSegment,
        int BestSupportScore,
        IReadOnlyCollection<int> DistractorSupportScores,
        int RelevantTermCount,
        int OverlappingConcepts);

    private sealed class QuizEnvelope
    {
        [JsonPropertyName("questions")]
        public List<QuizQuestionDraft> Questions { get; set; } = [];
    }

    private sealed class QuizQuestionDraft
    {
        public string? QuestionText { get; set; }
        public string? Type { get; set; }
        public string? Difficulty { get; set; }
        public string? OptionA { get; set; }
        public string? OptionB { get; set; }
        public string? OptionC { get; set; }
        public string? OptionD { get; set; }
        public string? CorrectAnswer { get; set; }
        public string? Explanation { get; set; }
        public string? EvidenceSnippet { get; set; }
        public string? SourceTopic { get; set; }

        public QuizQuestion ToEntity(QuizGenerationRequest request)
        {
            return new QuizQuestion
            {
                QuestionText = QuestionText?.Trim() ?? string.Empty,
                Type = string.IsNullOrWhiteSpace(Type) ? request.QuestionType : Type.Trim(),
                Difficulty = string.IsNullOrWhiteSpace(Difficulty) ? request.Difficulty : Difficulty.Trim(),
                OptionA = OptionA?.Trim(),
                OptionB = OptionB?.Trim(),
                OptionC = OptionC?.Trim(),
                OptionD = OptionD?.Trim(),
                CorrectAnswer = CorrectAnswer?.Trim() ?? string.Empty,
                Explanation = Explanation?.Trim() ?? string.Empty
            };
        }
    }
}
