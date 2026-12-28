using System;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Threading;

namespace Volo.Abp.Auditing;

public class AuditPropertyScopeProvider : IAuditPropertyScopeProvider, ITransientDependency
{
    private const string AuditPropertyScopeKey = "Volo.Abp.Auditing.AuditPropertyScope";

    protected IAmbientScopeProvider<AuditPropertyDisabledState> AuditPropertyDisabledState { get; }

    public AuditPropertyScopeProvider(IAmbientScopeProvider<AuditPropertyDisabledState> auditPropertyDisabledState)
    {
        AuditPropertyDisabledState = auditPropertyDisabledState;
    }

    public virtual IDisposable Disable(AuditPropertyTypes properties = AuditPropertyTypes.All)
    {
        return BeginScope(GetDisabledProperties() | properties);
    }

    public virtual IDisposable Enable(AuditPropertyTypes properties = AuditPropertyTypes.All)
    {
        return BeginScope(GetDisabledProperties() & ~properties);
    }

    public virtual bool IsEnabled(AuditPropertyTypes properties)
    {
        return (GetDisabledProperties() & properties) == AuditPropertyTypes.None;
    }

    protected virtual IDisposable BeginScope(AuditPropertyTypes disabledProperties)
    {
        return AuditPropertyDisabledState.BeginScope(AuditPropertyScopeKey, new AuditPropertyDisabledState(disabledProperties));
    }

    protected virtual AuditPropertyTypes GetDisabledProperties()
    {
        return AuditPropertyDisabledState.GetValue(AuditPropertyScopeKey)?.DisabledProperties ?? AuditPropertyTypes.None;
    }
}
