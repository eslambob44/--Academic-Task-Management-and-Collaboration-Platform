namespace Business_Layer.Options;

public class clsAiGradingSettings
{
    public int SessionMaxGrades { get; set; } = 100;
    public int DeadlineMinutes { get; set; } = 60;
    public int PerSubmissionTimeoutSeconds { get; set; } = 120;
    public int StaleGraceMinutes { get; set; } = 10;
    public int InstructionsMaxLength { get; set; } = 2000;
    public int MaxFeedbackLength { get; set; } = 2000;

    public string Provider { get; set; } = "Stub";
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://openrouter.ai/api/v1";
    public string Model { get; set; } = "meta/muse-ember-1.1:free";
    public string PdfEngine { get; set; } = string.Empty;
    public string AppName { get; set; } = "Academic Task Management Platform";
    public int MaxRetries { get; set; } = 3;
    public int MaxInputBytesPerSubmission { get; set; } = 10485760;
    public int RequestTimeoutSeconds { get; set; } = 150;
}
