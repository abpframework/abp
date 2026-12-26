namespace Volo.Abp.Auditing;

public class AuditPropertyOptions
{
    public AuditPropertyTypes DisabledProperties { get; }

    public AuditPropertyOptions(AuditPropertyTypes disabledProperties)
    {
        DisabledProperties = disabledProperties;
    }
}
