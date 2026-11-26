namespace DataAccess_Layer.Models;

public interface IProfileDto
{
    long Id { get; }
    long UserId { get; }
    bool IsDeleted { get; }
}
