using System;
using Volo.Abp.Domain.Entities;

namespace Volo.Abp.Auditing.App.Entities;

public abstract class AppEntityWithDisableAuditingPropertyBase : AggregateRoot<Guid>
{
    protected AppEntityWithDisableAuditingPropertyBase()
    {

    }

    protected AppEntityWithDisableAuditingPropertyBase(Guid id)
        : base(id)
    {
    }

    public string Name { get; set; }

    [DisableAuditing]
    public virtual string Secret { get; set; }
}

[Audited]
public class AppEntityWithOverriddenDisableAuditingProperty : AppEntityWithDisableAuditingPropertyBase
{
    protected AppEntityWithOverriddenDisableAuditingProperty()
    {

    }

    public AppEntityWithOverriddenDisableAuditingProperty(Guid id, string name, string secret)
        : base(id)
    {
        Name = name;
        Secret = secret;
    }

    public override string Secret { get; set; }
}
