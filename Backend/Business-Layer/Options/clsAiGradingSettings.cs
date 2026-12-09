namespace Business_Layer.Options;

public class clsAiGradingSettings
{
    public int SessionMaxGrades { get; set; } = 100;
    public int DeadlineMinutes { get; set; } = 60;
    public int PerSubmissionTimeoutSeconds { get; set; } = 120;
    public int StaleGraceMinutes { get; set; } = 10;
    public int InstructionsMaxLength { get; set; } = 2000;
    public int MaxFeedbackLength { get; set; } = 2000;
}
