using System.Collections.Generic;

namespace DataAccess_Layer.Models;

public class BulkAcceptResponseDTO
{
    public int AcceptedCount { get; set; }
    public int SkippedCount { get; set; }
    public IReadOnlyList<BulkAcceptResultItemDTO> Results { get; set; } = Array.Empty<BulkAcceptResultItemDTO>();
}