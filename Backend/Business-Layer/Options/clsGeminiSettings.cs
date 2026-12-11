namespace Business_Layer.Options;

public class clsGeminiSettings
{
    public string GeminiApiKey { get; set; } = string.Empty;
    public string ProModel { get; set; } = "gemini-3.1-pro-preview";
    public string FlashModel { get; set; } = "gemini-3-flash-preview";
    public double Temperature { get; set; } = 0.7;
    public int MaxOutputTokens { get; set; } = 8192;
    public int MaxRateLimitAttempts { get; set; } = 3;
    public int RetryDelayBaseMs { get; set; } = 2000;

    public string ApiKey => GeminiApiKey;
}