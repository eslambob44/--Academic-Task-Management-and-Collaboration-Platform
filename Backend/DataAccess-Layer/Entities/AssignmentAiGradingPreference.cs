namespace DataAccess_Layer.Entities;

public class AssignmentAiGradingPreference
{
    public long Id { get; set; }
    public long AssignmentId { get; set; }
    public string? DoctorInstructions { get; set; }
    public long? ModelAnswerFileId { get; set; }

    public Assignment? Assignment { get; set; }
    public FileRecord? ModelAnswerFile { get; set; }
}
