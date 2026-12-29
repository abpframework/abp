namespace Volo.Abp.Auditing;

public class AuditPropertyDisabledState
{
    public AuditPropertyTypes DisabledProperties { get; }

    public AuditPropertyDisabledState(AuditPropertyTypes disabledProperties)
    {
        DisabledProperties = disabledProperties;
    }
}
