using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Volo.Abp.Auditing;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Values;
using Volo.Abp.EntityFrameworkCore.ChangeTrackers;
using Volo.Abp.Json;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Reflection;
using Volo.Abp.Timing;

namespace Volo.Abp.EntityFrameworkCore.EntityHistory;

public class EntityHistoryHelper : IEntityHistoryHelper, ITransientDependency
{
    public ILogger<EntityHistoryHelper> Logger { get; set; }

    protected IAuditingStore AuditingStore { get; }
    protected IJsonSerializer JsonSerializer { get; }
    protected AbpAuditingOptions Options { get; }
    protected IAuditingHelper AuditingHelper { get; }
    protected IClock Clock { get; }

    protected AbpEfCoreNavigationHelper? AbpEfCoreNavigationHelper { get; set; }

    public EntityHistoryHelper(
        IAuditingStore auditingStore,
        IOptions<AbpAuditingOptions> options,
        IClock clock,
        IJsonSerializer jsonSerializer,
        IAuditingHelper auditingHelper)
    {
        Clock = clock;
        AuditingStore = auditingStore;
        JsonSerializer = jsonSerializer;
        AuditingHelper = auditingHelper;
        Options = options.Value;

        Logger = NullLogger<EntityHistoryHelper>.Instance;
    }

    public void InitializeNavigationHelper(AbpEfCoreNavigationHelper abpEfCoreNavigationHelper)
    {
        AbpEfCoreNavigationHelper = abpEfCoreNavigationHelper;
    }

    public virtual List<EntityChangeInfo> CreateChangeList(ICollection<EntityEntry> entityEntries)
    {
        var list = new List<EntityChangeInfo>();

        foreach (var entry in entityEntries)
        {
            if (!ShouldSaveEntityHistory(entry))
            {
                continue;
            }

            var entityChange = CreateEntityChangeOrNull(entry);
            if (entityChange == null)
            {
                continue;
            }

            list.Add(entityChange);
        }

        return list;
    }

    protected virtual EntityChangeInfo? CreateEntityChangeOrNull(EntityEntry entityEntry)
    {
        var entity = entityEntry.Entity;

        EntityChangeType changeType;
        switch (entityEntry.State)
        {
            case EntityState.Added:
                changeType = EntityChangeType.Created;
                break;
            case EntityState.Deleted:
                changeType = EntityChangeType.Deleted;
                break;
            case EntityState.Modified:
                changeType = IsDeleted(entityEntry) ? EntityChangeType.Deleted : EntityChangeType.Updated;
                break;
            case EntityState.Unchanged when HasNavigationPropertiesChanged(entityEntry):
                changeType = EntityChangeType.Updated; // Navigation property changes.
                break;
            case EntityState.Detached:
            default:
                return null;
        }

        var entityId = GetEntityId(entity);
        if (entityId == null && changeType != EntityChangeType.Created && !EntityHelper.IsValueObject(entity))
        {
            return null;
        }

        var entityType = entity.GetType();
        var entityFullName = entityType.FullName!;
        if (entityEntry.Metadata.HasSharedClrType && !entityEntry.Metadata.IsOwned())
        {
            entityFullName = entityEntry.Metadata.Name;
        }
        var entityChange = new EntityChangeInfo
        {
            ChangeType = changeType,
            EntityEntry = entityEntry,
            EntityId = entityId,
            EntityTypeFullName = entityFullName,
            PropertyChanges = GetPropertyChanges(entityEntry),
            EntityTenantId = GetTenantId(entity)
        };

        return entityChange;
    }

    protected virtual Guid? GetTenantId(object entity)
    {
        if (!(entity is IMultiTenant multiTenantEntity))
        {
            return null;
        }

        return multiTenantEntity.TenantId;
    }

    protected virtual DateTime GetChangeTime(EntityChangeInfo entityChange)
    {
        var entity = entityChange.EntityEntry.As<EntityEntry>().Entity;
        switch (entityChange.ChangeType)
        {
            case EntityChangeType.Created:
                return (entity as IHasCreationTime)?.CreationTime ?? Clock.Now;
            case EntityChangeType.Deleted:
                return (entity as IHasDeletionTime)?.DeletionTime ?? Clock.Now;
            case EntityChangeType.Updated:
                return (entity as IHasModificationTime)?.LastModificationTime ?? Clock.Now;
            default:
                throw new AbpException($"Unknown {nameof(EntityChangeInfo)}: {entityChange}");
        }
    }

    protected virtual string? GetEntityId(object entityAsObj)
    {
        if ((entityAsObj is IEntity entity))
        {
            var keys = entity.GetKeys();
            if (keys.All(k => k == null))
            {
                return null;
            }

            return keys.JoinAsString(",");
        }

        if (EntityHelper.IsValueObject(entityAsObj))
        {
            return null;
        }

        throw new AbpException($"Entities should implement the {typeof(IEntity).AssemblyQualifiedName} interface or {typeof(ValueObject).AssemblyQualifiedName} class! " +
                               $"Given entity does not implement it: {entityAsObj.GetType().AssemblyQualifiedName}");
    }

    /// <summary>
    /// Gets the property changes for this entry.
    /// </summary>
    protected virtual List<EntityPropertyChangeInfo> GetPropertyChanges(EntityEntry entityEntry)
    {
        var propertyChanges = new List<EntityPropertyChangeInfo>();
        var properties = entityEntry.Metadata.GetProperties();
        var isCreated = IsCreated(entityEntry);
        var isDeleted = IsDeleted(entityEntry);
        var isSoftDeleted = IsSoftDeleted(entityEntry);

        foreach (var property in properties)
        {
            if (entityEntry.Metadata.IsMappedToJson() && property.GetJsonPropertyName() == null)
            {
                continue;
            }

            var propertyEntry = entityEntry.Property(property.Name);
            if (ShouldSavePropertyHistory(propertyEntry, isCreated || isDeleted) && !isSoftDeleted)
            {
                var propertyType = DeterminePropertyTypeFromEntry(property, propertyEntry);

                propertyChanges.Add(new EntityPropertyChangeInfo
                {
                    NewValue = isDeleted ? null : JsonSerializer.Serialize(propertyEntry.CurrentValue!).TruncateWithPostfix(EntityPropertyChangeInfo.MaxValueLength),
                    OriginalValue = isCreated ? null : JsonSerializer.Serialize(propertyEntry.OriginalValue!).TruncateWithPostfix(EntityPropertyChangeInfo.MaxValueLength),
                    PropertyName = property.Name,
                    PropertyTypeFullName = propertyType.FullName!
                });
            }
        }

        foreach (var complexPropertyEntry in entityEntry.ComplexProperties)
        {
            AddComplexPropertyChanges(
                complexPropertyEntry,
                propertyChanges,
                isCreated,
                isDeleted,
                isSoftDeleted,
                parentPath: null);
        }

        if (AbpEfCoreNavigationHelper == null)
        {
            return propertyChanges;
        }

        foreach (var (navigationEntry, index) in entityEntry.Navigations.Select((value, i) => ( value, i )))
        {
            var propertyInfo = navigationEntry.Metadata.PropertyInfo;
            if (propertyInfo != null &&
                Attribute.IsDefined(propertyInfo, typeof(DisableAuditingAttribute), true))
            {
                continue;
            }

            if (navigationEntry.Metadata.TargetEntityType.IsMappedToJson() && navigationEntry is ReferenceEntry referenceEntry && referenceEntry.TargetEntry != null)
            {
                foreach (var propertyChange in GetPropertyChanges(referenceEntry.TargetEntry))
                {
                    propertyChange.PropertyName = $"{referenceEntry.Metadata.Name}.{propertyChange.PropertyName}";
                    propertyChanges.Add(propertyChange);
                }

                continue;
            }

            if (AbpEfCoreNavigationHelper.IsNavigationEntryModified(entityEntry, index))
            {
                var abpNavigationEntry = AbpEfCoreNavigationHelper.GetNavigationEntry(entityEntry, index);

                var isCollection = navigationEntry.Metadata.IsCollection;
                propertyChanges.Add(new EntityPropertyChangeInfo
                {
                    PropertyName = navigationEntry.Metadata.Name,
                    PropertyTypeFullName = navigationEntry.Metadata.ClrType.GetFirstGenericArgumentIfNullable().FullName!,
                    OriginalValue = GetNavigationPropertyValue(abpNavigationEntry?.OriginalValue, isCollection),
                    NewValue = GetNavigationPropertyValue(abpNavigationEntry?.CurrentValue, isCollection)
                });
            }
        }

        return propertyChanges;
    }

    protected virtual void AddComplexPropertyChanges(
        ComplexPropertyEntry complexPropertyEntry,
        List<EntityPropertyChangeInfo> propertyChanges,
        bool isCreated,
        bool isDeleted,
        bool isSoftDeleted,
        string? parentPath)
    {
        var complexPropertyInfo = complexPropertyEntry.Metadata.PropertyInfo;
        if (complexPropertyInfo != null && Attribute.IsDefined(complexPropertyInfo, typeof(DisableAuditingAttribute), true))
        {
            return;
        }

        var complexPropertyPath = parentPath == null
            ? complexPropertyEntry.Metadata.Name
            : $"{parentPath}.{complexPropertyEntry.Metadata.Name}";

        foreach (var propertyEntry in complexPropertyEntry.Properties)
        {
            if (ShouldSavePropertyHistory(propertyEntry, isCreated || isDeleted) && !isSoftDeleted)
            {
                var propertyType = DeterminePropertyTypeFromEntry(propertyEntry.Metadata, propertyEntry);

                propertyChanges.Add(new EntityPropertyChangeInfo
                {
                    NewValue = isDeleted ? null : JsonSerializer.Serialize(propertyEntry.CurrentValue!).TruncateWithPostfix(EntityPropertyChangeInfo.MaxValueLength),
                    OriginalValue = isCreated ? null : JsonSerializer.Serialize(propertyEntry.OriginalValue!).TruncateWithPostfix(EntityPropertyChangeInfo.MaxValueLength),
                    PropertyName = $"{complexPropertyPath}.{propertyEntry.Metadata.Name}",
                    PropertyTypeFullName = propertyType.FullName!
                });
            }
        }

        foreach (var nestedComplexPropertyEntry in complexPropertyEntry.ComplexProperties)
        {
            AddComplexPropertyChanges(
                nestedComplexPropertyEntry,
                propertyChanges,
                isCreated,
                isDeleted,
                isSoftDeleted,
                complexPropertyPath);
        }
    }

    /// <summary>
    /// Determines the CLR type of a property based on its EF Core metadata and the values in the given <see cref="PropertyEntry"/>.
    /// </summary>
    /// <param name="property">The EF Core property metadata that provides the declared CLR type.</param>
    /// <param name="propertyEntry">The property entry that contains the current and original values for the property.</param>
    /// <returns>
    /// The most specific CLR type inferred for the property. This is normally the property's declared CLR type (with
    /// nullable wrappers removed). If the declared type is <see cref="object"/>, the type is inferred from the
    /// runtime type of <see cref="PropertyEntry.CurrentValue"/> or, if that is <c>null</c>, from
    /// <see cref="PropertyEntry.OriginalValue"/>. If both values are <c>null</c>, the declared CLR type
    /// (which may remain <see cref="object"/>) is returned.
    /// </returns>
    protected virtual Type DeterminePropertyTypeFromEntry(IReadOnlyPropertyBase property, PropertyEntry propertyEntry)
    {
        var propertyType = property.ClrType.GetFirstGenericArgumentIfNullable();

        if (propertyType != typeof(object))
        {
            return propertyType;
        }

        if (propertyEntry.CurrentValue != null)
        {
            propertyType = propertyEntry.CurrentValue.GetType().GetFirstGenericArgumentIfNullable();
        }
        else if (propertyEntry.OriginalValue != null)
        {
            propertyType = propertyEntry.OriginalValue.GetType().GetFirstGenericArgumentIfNullable();
        }

        return propertyType;
    }

    protected virtual string? GetNavigationPropertyValue(object? entity, bool isCollection)
    {
        switch (entity)
        {
            case null:
                return null;

            case IEntity entryEntity:
                var keys = entryEntity.GetKeys();
                return keys.Length == 0 ? null : string.Join(", ",keys).TruncateWithPostfix(EntityPropertyChangeInfo.MaxValueLength);

            case IEnumerable enumerable:
                var keysList = new List<string>();
                foreach (var item in enumerable)
                {
                    var id = GetNavigationPropertyValue(item, false);
                    if (id != null)
                    {
                        keysList.Add(id);
                    }
                }

                if (keysList.Count == 0)
                {
                    return null;
                }

                var serializedKeysEnumerable = keysList.Count == 1 && !isCollection
                    ? keysList.First()
                    : JsonSerializer.Serialize(keysList);

                return serializedKeysEnumerable.TruncateWithPostfix(EntityPropertyChangeInfo.MaxValueLength);

            default:
                return null;
        }
    }

    protected virtual bool IsCreated(EntityEntry entityEntry)
    {
        return entityEntry.State == EntityState.Added;
    }

    protected virtual bool IsDeleted(EntityEntry entityEntry)
    {
        return entityEntry.State == EntityState.Deleted || IsSoftDeleted(entityEntry);
    }

    protected virtual bool IsSoftDeleted(EntityEntry entityEntry)
    {
        var entity = entityEntry.Entity;
        return entity is ISoftDelete && entity.As<ISoftDelete>().IsDeleted;
    }

    protected virtual bool ShouldSaveEntityHistory(EntityEntry entityEntry, bool defaultValue = false)
    {
        if (entityEntry.State == EntityState.Detached)
        {
            return false;
        }

        var entityType = entityEntry.Metadata.ClrType;

        if (!EntityHelper.IsEntity(entityType) && !EntityHelper.IsValueObject(entityType))
        {
            return false;
        }

        var isEntityHistoryEnabled = AuditingHelper.IsEntityHistoryEnabled(entityType);
        if (isEntityHistoryEnabled && HasNavigationPropertiesChanged(entityEntry))
        {
            return true;
        }

        return isEntityHistoryEnabled || defaultValue;
    }

    protected virtual bool HasNavigationPropertiesChanged(EntityEntry entityEntry)
    {
        return Options.SaveEntityHistoryWhenNavigationChanges &&
               AbpEfCoreNavigationHelper != null &&
               AbpEfCoreNavigationHelper.IsEntityEntryModified(entityEntry);
    }

    protected virtual bool ShouldSavePropertyHistory(PropertyEntry propertyEntry, bool defaultValue)
    {
        if (propertyEntry.Metadata.Name == "Id")
        {
            return false;
        }

        // Attribute.IsDefined also finds the attributes of an overridden base property; PropertyInfo.IsDefined does not.
        var propertyInfo = propertyEntry.Metadata.PropertyInfo;
        if (propertyInfo != null && Attribute.IsDefined(propertyInfo, typeof(DisableAuditingAttribute), true))
        {
            return false;
        }

        var entityType = propertyEntry.EntityEntry.Entity.GetType();
        if (entityType.IsDefined(typeof(DisableAuditingAttribute), true))
        {
            if (propertyInfo == null || !Attribute.IsDefined(propertyInfo, typeof(AuditedAttribute), true))
            {
                return false;
            }
        }

        if (propertyInfo != null && IsBaseAuditProperty(propertyInfo, entityType))
        {
            return false;
        }

        if (propertyEntry.OriginalValue is ExtraPropertyDictionary originalValue && propertyEntry.CurrentValue is ExtraPropertyDictionary currentValue)
        {
            if (originalValue.IsNullOrEmpty() && currentValue.IsNullOrEmpty())
            {
                return false;
            }

            if (!originalValue.Select(x => x.Key).SequenceEqual(currentValue.Select(x => x.Key)))
            {
                return true;
            }

            if (!originalValue.Select(x => x.Value).SequenceEqual(currentValue.Select(x => x.Value)))
            {
                return true;
            }

            return defaultValue;
        }

        var isModified = !(propertyEntry.OriginalValue?.Equals(propertyEntry.CurrentValue) ?? propertyEntry.CurrentValue == null);
        if (isModified)
        {
            return true;
        }

        return defaultValue;
    }

    protected virtual bool IsBaseAuditProperty(PropertyInfo propertyInfo, Type entityType)
    {
        if (entityType.IsAssignableTo<IHasCreationTime>()
            && propertyInfo.Name == nameof(IHasCreationTime.CreationTime))
        {
            return true;
        }

        if (entityType.IsAssignableTo<IMayHaveCreator>()
            && propertyInfo.Name == nameof(IMayHaveCreator.CreatorId))
        {
            return true;
        }

        if (entityType.IsAssignableTo<IMustHaveCreator>()
            && propertyInfo.Name == nameof(IMustHaveCreator.CreatorId))
        {
            return true;
        }

        if (entityType.IsAssignableTo<IHasModificationTime>()
            && propertyInfo.Name == nameof(IHasModificationTime.LastModificationTime))
        {
            return true;
        }

        if (entityType.IsAssignableTo<IModificationAuditedObject>()
            && propertyInfo.Name == nameof(IModificationAuditedObject.LastModifierId))
        {
            return true;
        }

        if (entityType.IsAssignableTo<ISoftDelete>()
            && propertyInfo.Name == nameof(ISoftDelete.IsDeleted))
        {
            return true;
        }

        if (entityType.IsAssignableTo<IHasDeletionTime>()
            && propertyInfo.Name == nameof(IHasDeletionTime.DeletionTime))
        {
            return true;
        }

        if (entityType.IsAssignableTo<IDeletionAuditedObject>()
            && propertyInfo.Name == nameof(IDeletionAuditedObject.DeleterId))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Updates change time, entity id and foreign keys after SaveChanges is called.
    /// </summary>
    public virtual void UpdateChangeList(List<EntityChangeInfo> entityChanges)
    {
        foreach (var entityChange in entityChanges)
        {
            /* Update change time */

            entityChange.ChangeTime = GetChangeTime(entityChange);

            /* Update entity id */

            var entityEntry = entityChange.EntityEntry.As<EntityEntry>();
            entityChange.EntityId = GetEntityId(entityEntry.Entity);

            /* Update foreign keys */

            var foreignKeys = entityEntry.Metadata.GetForeignKeys();

            foreach (var foreignKey in foreignKeys)
            {
                foreach (var property in foreignKey.Properties)
                {
                    var propertyEntry = entityEntry.Property(property.Name);
                    var propertyChange = entityChange.PropertyChanges.FirstOrDefault(pc => pc.PropertyName == property.Name);

                    if (propertyChange == null)
                    {
                        if (!(propertyEntry.OriginalValue?.Equals(propertyEntry.CurrentValue) ?? propertyEntry.CurrentValue == null))
                        {
                            // Add foreign key
                            entityChange.PropertyChanges.Add(new EntityPropertyChangeInfo
                            {
                                NewValue = JsonSerializer.Serialize(propertyEntry.CurrentValue!),
                                OriginalValue = JsonSerializer.Serialize(propertyEntry.OriginalValue!),
                                PropertyName = property.Name,
                                PropertyTypeFullName = property.ClrType.GetFirstGenericArgumentIfNullable().FullName!
                            });
                        }

                        continue;
                    }

                    if (propertyChange.OriginalValue == propertyChange.NewValue)
                    {
                        var newValue = JsonSerializer.Serialize(propertyEntry.CurrentValue!);
                        if (newValue == propertyChange.NewValue)
                        {
                            // No change
                            entityChange.PropertyChanges.Remove(propertyChange);
                        }
                        else
                        {
                            // Update foreign key
                            propertyChange.NewValue = newValue.TruncateWithPostfix(EntityPropertyChangeInfo.MaxValueLength);
                        }
                    }
                }
            }
        }
    }
}
