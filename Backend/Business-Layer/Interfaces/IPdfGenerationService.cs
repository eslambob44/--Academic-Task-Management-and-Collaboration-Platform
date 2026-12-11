using Business_Layer.Models;
using DataAccess_Layer.Models;

namespace Business_Layer.Interfaces;

public interface IPdfGenerationService
{
    byte[] GenerateAssignmentPdf(AssignmentPdfDataDTO data);

    byte[] GenerateSubjectPdf(SubjectPdfDataDTO data);

    byte[] GenerateAiGradingReportPdf(
        string assignmentName,
        string doctorInstructions,
        IReadOnlyList<GradedSubmissionRecord> gradedSubmissions);
}
