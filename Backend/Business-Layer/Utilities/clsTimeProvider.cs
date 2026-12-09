namespace Business_Layer.Utilities;

public class clsTimeProvider
{
    public virtual DateTime GetUtcNow() => DateTime.UtcNow;
}
