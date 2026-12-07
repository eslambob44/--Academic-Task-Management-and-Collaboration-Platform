using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Business_Layer.Models;

public class BulkAcceptStudentsRequest
{
    [Range(1, long.MaxValue, ErrorMessage = "A valid enrolled subject is required.")]
    public long? SubjectOwnerId { get; set; }

    public List<string>? StudentCardIds { get; set; }
}