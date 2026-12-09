using Business_Layer.Models;

namespace Business_Layer.Interfaces;

public interface IAssignmentGrader
{
    Task<GraderGradeResult> GradeAsync(GraderGradeRequest request, CancellationToken cancellationToken = default);
}
