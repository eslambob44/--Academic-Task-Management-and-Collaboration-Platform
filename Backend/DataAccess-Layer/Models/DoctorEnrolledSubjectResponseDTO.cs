namespace DataAccess_Layer.Models;

public class DoctorEnrolledSubjectResponseDTO
{
    public long SubjectId { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<string> DepartmentNames { get; set; } = new();
    public long SubjectOwnerId { get; set; }
    public List<SubjectMemberDoctorDTO> Doctors { get; set; } = new();
    public List<SubjectMemberDoctorDTO> Tas { get; set; } = new();
    public List<SubjectLeaderCandidateDTO> Leaders { get; set; } = new();
    public int AcceptedStudentsCount { get; set; }
}
