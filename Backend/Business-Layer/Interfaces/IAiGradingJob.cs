namespace Business_Layer.Interfaces;

public interface IAiGradingJob
{
    Task RunAsync(Guid requestId);
}
