namespace Business_Layer.Options;

public class clsEmailConfirmationSettings
{
    /// <summary>Public base URL the confirmation link points at, e.g. https://localhost:7062. Must not be empty.</summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>Path of the endpoint that consumes the token.</summary>
    public string ConfirmPath { get; set; } = "/api/student/confirm-email";

    /// <summary>Path of the doctor endpoint that consumes the token.</summary>
    public string DoctorConfirmPath { get; set; } = "/api/doctor/confirm-email";

    /// <summary>Minutes an unconfirmed account survives before it is deleted.</summary>
    public int AccountLifetimeMinutes { get; set; } = 20;
}
