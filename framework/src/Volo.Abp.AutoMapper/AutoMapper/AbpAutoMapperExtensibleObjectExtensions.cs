using System.Collections.Generic;
using Volo.Abp.AutoMapper;
using Volo.Abp.Data;
using Volo.Abp.ObjectExtending;

namespace AutoMapper;

public static class AbpAutoMapperExtensibleObjectExtensions
{
    public static IMappingExpression<TSource, TDestination>
        MapExtraProperties<TSource, TDestination>(
            this IMappingExpression<TSource, TDestination> mappingExpression,
            MappingPropertyDefinitionChecks? definitionChecks = null,
            string[]? ignoredProperties = null,
            bool mapToRegularProperties = false)
    {
        var sourceIsExtensible =
            typeof(IHasExtraProperties).IsAssignableFrom(typeof(TSource));

        var destinationIsExtensible =
            typeof(IHasExtraProperties).IsAssignableFrom(typeof(TDestination));

        if (sourceIsExtensible && destinationIsExtensible)
        {
            mappingExpression.ForMember(
                nameof(IHasExtraProperties.ExtraProperties),
                options => options.MapFrom(
                    (source, destination, extraProps) =>
                    {
                        var result =
                            extraProps is IDictionary<string, object?> properties
                                ? new Dictionary<string, object?>(properties)
                                : new Dictionary<string, object?>();

                        if (source is not IHasExtraProperties extensibleSource ||
                            destination is not IHasExtraProperties extensibleDestination ||
                            extensibleSource.ExtraProperties == null ||
                            extensibleDestination.ExtraProperties == null)
                        {
                            return result;
                        }

                        ExtensibleObjectMapper.MapExtraPropertiesTo(
                            typeof(TSource),
                            typeof(TDestination),
                            extensibleSource.ExtraProperties,
                            result,
                            definitionChecks,
                            ignoredProperties
                        );

                        return result;
                    })
            );
        }
        else if (destinationIsExtensible)
        {
            mappingExpression.ForMember(
                nameof(IHasExtraProperties.ExtraProperties),
                options => options.Ignore()
            );
        }

        if (sourceIsExtensible)
        {
            mappingExpression.ForSourceMember(
                nameof(IHasExtraProperties.ExtraProperties),
                options => options.DoNotValidate()
            );
        }

        return mappingExpression.AfterMap((source, destination, context) =>
        {
            if (mapToRegularProperties &&
                destination is IHasExtraProperties extensibleDestination)
            {
                extensibleDestination.SetExtraPropertiesToRegularProperties();
            }

            ExtensibleObjectMapper.MapBetweenExtraAndRegularProperties(
                source,
                destination,
                definitionChecks,
                ignoredProperties
            );
        });
    }

    public static IMappingExpression<TSource, TDestination> IgnoreExtraProperties<TSource, TDestination>(
        this IMappingExpression<TSource, TDestination> mappingExpression)
        where TDestination : IHasExtraProperties
        where TSource : IHasExtraProperties
    {
        return mappingExpression.Ignore(x => x.ExtraProperties);
    }
}
