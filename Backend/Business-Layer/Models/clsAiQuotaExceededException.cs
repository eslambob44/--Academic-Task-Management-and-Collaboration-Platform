namespace Business_Layer.Models;

public class clsAiQuotaExceededException : Exception
{
    public clsAiQuotaExceededException(string message) : base(message) { }
    public clsAiQuotaExceededException(string message, Exception innerException) : base(message, innerException) { }
}