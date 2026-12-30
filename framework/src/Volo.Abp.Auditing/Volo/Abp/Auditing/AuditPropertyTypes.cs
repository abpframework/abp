using System;

namespace Volo.Abp.Auditing;

/// <summary>
/// The audit properties that are automatically set by <see cref="IAuditPropertySetter"/>.
/// </summary>
[Flags]
public enum AuditPropertyTypes
{
    None = 0,

    CreationTime = 1 << 0,

    CreatorId = 1 << 1,

    LastModificationTime = 1 << 2,

    LastModifierId = 1 << 3,

    DeletionTime = 1 << 4,

    DeleterId = 1 << 5,

    Creation = CreationTime | CreatorId,

    Modification = LastModificationTime | LastModifierId,

    Deletion = DeletionTime | DeleterId,

    All = Creation | Modification | Deletion
}
