using System.ComponentModel.DataAnnotations;

namespace api_layer.Models;

public class StudentJoinSubjectRequest
{
    [Range(1, long.MaxValue, ErrorMessage = "A valid subject owner is required.")]
    public long SubjectOwnerId { get; set; }
}