namespace DataAccess_Layer.Models;

public class AssignmentSubmissionsKeysetPageDTO
{
    public AssignmentSubmissionsSummaryDTO Summary { get; set; } = new();
    public int PageSize { get; set; }
    public bool HasMore { get; set; }
    public string? NextCursor { get; set; }
    public List<AssignmentSubmissionItemDTO> Items { get; set; } = new();
}
