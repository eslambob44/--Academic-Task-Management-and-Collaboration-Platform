namespace Business_Layer.Options;

public class clsEmailSettings
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; }
    public string Security { get; set; } = "StartTlsWhenAvailable";
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = string.Empty;
}
