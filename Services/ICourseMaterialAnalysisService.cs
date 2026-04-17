using StudyForgeAI.Models;

namespace StudyForgeAI.Services;

public interface ICourseMaterialAnalysisService
{
    CourseMaterialProfile Analyze(string extractedText);
}
