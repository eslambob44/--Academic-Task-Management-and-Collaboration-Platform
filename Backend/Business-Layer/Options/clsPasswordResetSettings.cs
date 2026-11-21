namespace Business_Layer.Options;

public class clsPasswordResetSettings
{
    public int CodeLifetimeMinutes { get; set; } = 3;
    public int ResendCooldownSeconds { get; set; } = 60;
    public int MaxAttempts { get; set; } = 5;

    /// <summary>Inclusive lower bound of the generated code.</summary>
    public int CodeMin { get; set; } = 100000;

    /// <summary>Exclusive upper bound of the generated code.</summary>
    public int CodeMax { get; set; } = 1000000;

    /// <summary>Secret used to key the code hash. Must not be empty.</summary>
    public string HmacKey { get; set; } = string.Empty;
}
