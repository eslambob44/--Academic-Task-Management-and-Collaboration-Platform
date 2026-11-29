namespace DataAccess_Layer.Models;

public class SubjectMembersResponseDTO
{
    public List<SubjectMemberDoctorDTO> Doctors { get; set; } = new();
    public List<SubjectMemberDoctorDTO> Tas { get; set; } = new();
    public List<SubjectLeaderCandidateDTO> Leaders { get; set; } = new();
}

public class SubjectMemberDoctorDTO
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}
