using System;
using Volo.Abp.Domain.Entities;

namespace Volo.Abp.Auditing.App.Entities;

public abstract class AppEntityWithAuditedPropertyBase : AggregateRoot<Guid>
{
    protected AppEntityWithAuditedPropertyBase()
    {

    }

    protected AppEntityWithAuditedPropertyBase(Guid id)
        : base(id)
    {
    }

    [Audited]
    public virtual string Name { get; set; }
}

[DisableAuditing]
public class AppEntityWithOverriddenAuditedProperty : AppEntityWithAuditedPropertyBase
{
    protected AppEntityWithOverriddenAuditedProperty()
    {

    }

    public AppEntityWithOverriddenAuditedProperty(Guid id, string name, string other)
        : base(id)
    {
        Name = name;
        Other = other;
    }

    public override string Name { get; set; }

    public string Other { get; set; }
}
