namespace DataAccess_Layer.Entities;

public class Assignment
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public long SubjectOwnerId { get; set; }
    public long? DriveFolderId { get; set; }
    public SubmissionType SubmissionType { get; set; }
    public decimal MaxGrade { get; set; }
    public DateTime DeadlineUtc { get; set; }
    public long? AddedDoctorId { get; set; }
    public long? AddedLeaderId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public bool IsDeleted { get; set; } = false;

    public string? AiInstructions { get; set; }
    public long? AiAnswerFileId { get; set; }
    public FileRecord? AiAnswerFile { get; set; }

    public EnrolledSubject? EnrolledSubject { get; set; }
    public DriveFolder? DriveFolder { get; set; }
    public Doctor? AddedDoctor { get; set; }
    public Student? AddedLeader { get; set; }

    public ICollection<AssignmentSubmission> Submissions { get; set; } =
        new List<AssignmentSubmission>();
}
