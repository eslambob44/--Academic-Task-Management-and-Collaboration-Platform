using Business_Layer.Interfaces;
using Business_Layer.Models;

namespace Business_Layer.Services;

public class clsStubAssignmentGrader : IAssignmentGrader
{
    public Task<GraderGradeResult> GradeAsync(GraderGradeRequest request, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new GraderGradeResult
        {
            Grade = 0m,
            Feedback = "AI grading is not configured."
        });
    }
}
