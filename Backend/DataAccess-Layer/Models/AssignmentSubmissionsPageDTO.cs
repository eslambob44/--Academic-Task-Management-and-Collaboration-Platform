namespace DataAccess_Layer.Models;

public class AssignmentSubmissionsPageDTO
{
    public AssignmentSubmissionsSummaryDTO Summary { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public List<AssignmentSubmissionItemDTO> Items { get; set; } = new();
}
