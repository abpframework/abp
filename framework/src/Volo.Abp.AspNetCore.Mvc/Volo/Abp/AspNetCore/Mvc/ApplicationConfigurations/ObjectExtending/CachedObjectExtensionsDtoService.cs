using System;
using System.Collections.Generic;
using System.Linq;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Localization;
using Volo.Abp.ObjectExtending;
using Volo.Abp.ObjectExtending.Modularity;
using Volo.Abp.Reflection;

namespace Volo.Abp.AspNetCore.Mvc.ApplicationConfigurations.ObjectExtending;

public class CachedObjectExtensionsDtoService : ICachedObjectExtensionsDtoService, ISingletonDependency
{
    protected IExtensionPropertyAttributeDtoFactory ExtensionPropertyAttributeDtoFactory { get; }
    protected volatile ObjectExtensionsDto? CachedValue;
    protected readonly object SyncLock = new object();

    public CachedObjectExtensionsDtoService(IExtensionPropertyAttributeDtoFactory extensionPropertyAttributeDtoFactory)
    {
        ExtensionPropertyAttributeDtoFactory = extensionPropertyAttributeDtoFactory;
    }

    public virtual ObjectExtensionsDto Get()
    {
        if (CachedValue == null)
        {
            lock (SyncLock)
            {
                if (CachedValue == null)
                {
                    CachedValue = GenerateCacheValue();
                }
            }
        }

        return CachedValue;
    }

    protected virtual ObjectExtensionsDto GenerateCacheValue()
    {
        var objectExtensionsDto = new ObjectExtensionsDto
        {
            Modules = new Dictionary<string, ModuleExtensionDto>(),
            Enums = new Dictionary<string, ExtensionEnumDto>()
        };

        foreach (var moduleConfig in ObjectExtensionManager.Instance.Modules())
        {
            objectExtensionsDto.Modules[moduleConfig.Key] = CreateModuleExtensionDto(moduleConfig.Value);
        }

        FillEnums(objectExtensionsDto);

        return objectExtensionsDto;
    }

    protected virtual ModuleExtensionDto CreateModuleExtensionDto(
        ModuleExtensionConfiguration moduleConfig)
    {
        var moduleExtensionDto = new ModuleExtensionDto
        {
            Entities = new Dictionary<string, EntityExtensionDto>()
        };

        foreach (var objectConfig in moduleConfig.Entities)
        {
            moduleExtensionDto.Entities[objectConfig.Key] = GetEntityExtensionDto(objectConfig.Value);
        }

        foreach (var customConfig in moduleConfig.Configuration.Where(c => !c.Key.StartsWith("_")))
        {
            moduleExtensionDto.Configuration[customConfig.Key] = customConfig.Value;
        }

        return moduleExtensionDto;
    }

    protected virtual EntityExtensionDto GetEntityExtensionDto(
        EntityExtensionConfiguration entityConfig)
    {
        var entityExtensionDto = new EntityExtensionDto
        {
            Properties = new Dictionary<string, ExtensionPropertyDto>(),
            Configuration = new Dictionary<string, object>()
        };

        var properties = entityConfig.GetProperties();
        foreach (var propertyConfig in properties)
        {
            if (!IsAvailableToClients(propertyConfig, properties))
            {
                continue;
            }

            entityExtensionDto.Properties[propertyConfig.Name] = CreateExtensionPropertyDto(propertyConfig);
        }

        foreach (var customConfig in entityConfig.Configuration.Where(c => !c.Key.StartsWith("_")))
        {
            entityExtensionDto.Configuration[customConfig.Key] = customConfig.Value;
        }

        return entityExtensionDto;
    }

    protected virtual bool IsAvailableToClients(
        ExtensionPropertyConfiguration propertyConfig,
        IReadOnlyList<ExtensionPropertyConfiguration> properties)
    {
        if (!propertyConfig.IsAvailableToClients)
        {
            return false;
        }

        // The text property of a lookup is not available when the lookup property itself is not available to the clients.
        var lookupProperty = properties.FirstOrDefault(p =>
            !p.UI.Lookup.Url.IsNullOrEmpty() && propertyConfig.Name == $"{p.Name}_Text");

        return lookupProperty == null || lookupProperty.IsAvailableToClients;
    }

    protected virtual ExtensionPropertyDto CreateExtensionPropertyDto(
        ExtensionPropertyConfiguration propertyConfig)
    {
        var extensionPropertyDto = new ExtensionPropertyDto
        {
            Type = TypeHelper.GetFullNameHandlingNullableAndGenerics(propertyConfig.Type),
            TypeSimple = GetSimpleTypeName(propertyConfig),
            Attributes = new List<ExtensionPropertyAttributeDto>(),
            DisplayName = CreateDisplayNameDto(propertyConfig),
            Configuration = new Dictionary<string, object>(),
            DefaultValue = propertyConfig.GetDefaultValue(),
            Api = new ExtensionPropertyApiDto
            {
                OnGet = new ExtensionPropertyApiGetDto
                {
                    IsAvailable = propertyConfig.Api.OnGet.IsAvailable
                },
                OnCreate = new ExtensionPropertyApiCreateDto
                {
                    IsAvailable = propertyConfig.Api.OnCreate.IsAvailable
                },
                OnUpdate = new ExtensionPropertyApiUpdateDto
                {
                    IsAvailable = propertyConfig.Api.OnUpdate.IsAvailable
                }
            },
            Ui = new ExtensionPropertyUiDto
            {
                OnCreateForm = new ExtensionPropertyUiFormDto
                {
                    IsVisible = propertyConfig.UI.OnCreateForm.IsVisible
                },
                OnEditForm = new ExtensionPropertyUiFormDto
                {
                    IsVisible = propertyConfig.UI.OnEditForm.IsVisible
                },
                OnTable = new ExtensionPropertyUiTableDto
                {
                    IsVisible = propertyConfig.UI.OnTable.IsVisible
                }
            },
            Policy = new ExtensionPropertyPolicyDto
            {
                GlobalFeatures = new ExtensionPropertyGlobalFeaturePolicyDto
                {
                    Features = propertyConfig.Policy.GlobalFeatures.Features,
                    RequiresAll = propertyConfig.Policy.GlobalFeatures.RequiresAll
                },
                Features = new ExtensionPropertyFeaturePolicyDto
                {
                    Features = propertyConfig.Policy.Features.Features,
                    RequiresAll = propertyConfig.Policy.Features.RequiresAll
                },
                Permissions = new ExtensionPropertyPermissionPolicyDto
                {
                    PermissionNames = propertyConfig.Policy.Permissions.PermissionNames,
                    RequiresAll = propertyConfig.Policy.Permissions.RequiresAll
                }
            }
        };

        if (!propertyConfig.UI.Lookup.Url.IsNullOrEmpty())
        {
            extensionPropertyDto.Ui.Lookup = new ExtensionPropertyUiLookupDto
            {
                Url = propertyConfig.UI.Lookup.Url,
                ResultListPropertyName = propertyConfig.UI.Lookup.ResultListPropertyName,
                DisplayPropertyName = propertyConfig.UI.Lookup.DisplayPropertyName,
                ValuePropertyName = propertyConfig.UI.Lookup.ValuePropertyName,
                FilterParamName = propertyConfig.UI.Lookup.FilterParamName
            };
        }

        foreach (var attribute in propertyConfig.Attributes)
        {
            extensionPropertyDto.Attributes.Add(
                ExtensionPropertyAttributeDtoFactory.Create(attribute)
            );
        }

        foreach (var customConfig in propertyConfig.Configuration.Where(c => !c.Key.StartsWith("_")))
        {
            extensionPropertyDto.Configuration[customConfig.Key] = customConfig.Value;
        }

        return extensionPropertyDto;
    }

    protected virtual string GetSimpleTypeName(ExtensionPropertyConfiguration propertyConfig)
    {
        if (propertyConfig.Type.IsEnum)
        {
            return "enum";
        }

        if (propertyConfig.IsDate())
        {
            return "date";
        }

        if (propertyConfig.IsDateTime())
        {
            return "datetime";
        }

        return TypeHelper.GetSimplifiedName(propertyConfig.Type);
    }

    protected virtual LocalizableStringDto? CreateDisplayNameDto(ExtensionPropertyConfiguration propertyConfig)
    {
        if (propertyConfig.DisplayName == null)
        {
            return null;
        }

        if (propertyConfig.DisplayName is LocalizableString localizableStringInstance)
        {
            return new LocalizableStringDto(
                localizableStringInstance.Name,
                localizableStringInstance.ResourceName
            );
        }

        if (propertyConfig.DisplayName is FixedLocalizableString fixedLocalizableString)
        {
            // "_" means don't use the default resource, but directly use the name.
            return new LocalizableStringDto(fixedLocalizableString.Value, "_");
        }

        return null;
    }

    protected virtual void FillEnums(ObjectExtensionsDto objectExtensionsDto)
    {
        var enumProperties = ObjectExtensionManager.Instance.Modules().Values
            .SelectMany(
                m => m.Entities.Values.SelectMany(
                    e => e.GetProperties()
                )
            )
            .Where(p => p.Type.IsEnum || TypeHelper.IsNullableEnum(p.Type))
            .ToList();

        foreach (var enumProperty in enumProperties)
        {
            if (TypeHelper.IsNullableEnum(enumProperty.Type))
            {
                objectExtensionsDto.Enums[Nullable.GetUnderlyingType(enumProperty.Type)!.FullName + "?"] = CreateExtensionEnumDto(enumProperty);
            }
            else
            {
                objectExtensionsDto.Enums[enumProperty.Type.FullName!] = CreateExtensionEnumDto(enumProperty);
            }
        }
    }

    protected virtual ExtensionEnumDto CreateExtensionEnumDto(ExtensionPropertyConfiguration enumProperty)
    {
        var extensionEnumDto = new ExtensionEnumDto
        {
            Fields = new List<ExtensionEnumFieldDto>(),
            LocalizationResource = enumProperty.GetLocalizationResourceNameOrNull()
        };

        var enumType = enumProperty.Type.IsEnum
            ? enumProperty.Type
            : TypeHelper.IsNullableEnum(enumProperty.Type)
                ? Nullable.GetUnderlyingType(enumProperty.Type)
                : null;

        if (enumType == null)
        {
            return extensionEnumDto;
        }

        foreach (var enumValue in enumType.GetEnumValues())
        {
            extensionEnumDto.Fields.Add(
                new ExtensionEnumFieldDto
                {
                    Name = enumType.GetEnumName(enumValue)!,
                    Value = enumValue
                }
            );
        }

        return extensionEnumDto;
    }
}
