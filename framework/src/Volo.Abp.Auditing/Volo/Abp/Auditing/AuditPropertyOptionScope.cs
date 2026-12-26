using System;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Threading;

namespace Volo.Abp.Auditing;

public class AuditPropertyOptionScope : IAuditPropertyOptionScope, ITransientDependency
{
    private const string AuditPropertyOptionScopeKey = "Volo.Abp.Auditing.AuditPropertyOptionScope";

    protected IAmbientScopeProvider<AuditPropertyOptions> AuditPropertyOptions { get; }

    public AuditPropertyOptionScope(IAmbientScopeProvider<AuditPropertyOptions> auditPropertyOptions)
    {
        AuditPropertyOptions = auditPropertyOptions;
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
        return AuditPropertyOptions.BeginScope(AuditPropertyOptionScopeKey, new AuditPropertyOptions(disabledProperties));
    }

    protected virtual AuditPropertyTypes GetDisabledProperties()
    {
        return AuditPropertyOptions.GetValue(AuditPropertyOptionScopeKey)?.DisabledProperties ?? AuditPropertyTypes.None;
    }
}
