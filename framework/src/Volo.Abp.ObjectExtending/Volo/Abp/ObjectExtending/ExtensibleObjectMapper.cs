using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using JetBrains.Annotations;
using Volo.Abp.Data;

namespace Volo.Abp.ObjectExtending;

public static class ExtensibleObjectMapper
{
    /// <summary>
    /// Copies extra properties from the <paramref name="source"/> object
    /// to the <paramref name="destination"/> object.
    ///
    /// Checks property definitions (over the <see cref="ObjectExtensionManager"/>)
    /// based on the <paramref name="definitionChecks"/> preference.
    /// </summary>
    /// <typeparam name="TSource">Source class type</typeparam>
    /// <typeparam name="TDestination">Destination class type</typeparam>
    /// <param name="source">The source object</param>
    /// <param name="destination">The destination object</param>
    /// <param name="definitionChecks">
    ///     Controls which properties to map.
    /// </param>
    /// <param name="ignoredProperties">Used to ignore some properties</param>
    public static void MapExtraPropertiesTo<TSource, TDestination>(
        [NotNull] TSource source,
        [NotNull] TDestination destination,
        MappingPropertyDefinitionChecks? definitionChecks = null,
        string[]? ignoredProperties = null)
    {
        Check.NotNull(source, nameof(source));
        Check.NotNull(destination, nameof(destination));

        var sourceType = typeof(TSource);
        var destinationType = typeof(TDestination);

        var extensibleSource =
            source is IHasExtraProperties sourceWithExtraProperties
                ? sourceWithExtraProperties
                : null;

        if (extensibleSource != null)
        {
            Check.NotNull(
                extensibleSource.ExtraProperties,
                nameof(extensibleSource.ExtraProperties));
        }

        var extensibleDestination =
            destination is IHasExtraProperties extensible
                ? extensible
                : null;

        if (extensibleDestination != null)
        {
            Check.NotNull(
                extensibleDestination.ExtraProperties,
                nameof(extensibleDestination.ExtraProperties));
        }

        if (extensibleSource == null &&
            extensibleDestination == null)
        {
            throw new ArgumentException(
                "At least one object must implement IHasExtraProperties.");
        }

        var sourceObjectExtension =
            ObjectExtensionManager.Instance.GetOrNull(sourceType);

        var destinationObjectExtension =
            ObjectExtensionManager.Instance.GetOrNull(destinationType);

        if (extensibleSource != null)
        {
            foreach (var keyValue in extensibleSource.ExtraProperties)
            {
                if (ignoredProperties?.Contains(keyValue.Key) == true)
                {
                    continue;
                }

                var sourceDefinition =
                    sourceObjectExtension?.GetPropertyOrNull(keyValue.Key);

                var canMapExtraProperty = CanMapProperty(
                    keyValue.Key,
                    sourceObjectExtension,
                    destinationObjectExtension,
                    definitionChecks,
                    ignoredProperties);

                if (canMapExtraProperty && extensibleDestination != null)
                {
                    extensibleDestination.SetProperty(
                        keyValue.Key, keyValue.Value);
                }

                if (sourceDefinition?.AutoMapToNormalProperty != true)
                {
                    continue;
                }

                var usesDefaultChecks =
                    definitionChecks == null ||
                    definitionChecks == MappingPropertyDefinitionChecks.Null;

                if (canMapExtraProperty ||
                    (usesDefaultChecks &&
                     sourceDefinition.CheckPairDefinitionOnMapping != true))
                {
                    TryMapToNormalProperty(
                        destination!,
                        destinationType,
                        keyValue.Key,
                        keyValue.Value);
                }
            }

            MapAttributedProperties(
                extensibleSource,
                destination!,
                destinationType,
                sourceObjectExtension,
                destinationObjectExtension,
                definitionChecks,
                ignoredProperties);
        }

        if (extensibleDestination != null)
        {
                MapNormalPropertiesToExtraProperties(
                    source!,
                    extensibleDestination,
                    sourceType,
                    sourceObjectExtension,
                    destinationObjectExtension,
                    definitionChecks,
                    ignoredProperties
                );
        }
    }
    private static void MapNormalPropertiesToExtraProperties(
    object source,
    IHasExtraProperties destination,
    Type sourceType,
    ObjectExtensionInfo? sourceObjectExtension,
    ObjectExtensionInfo? destinationObjectExtension,
    MappingPropertyDefinitionChecks? definitionChecks,
    string[]? ignoredProperties)
    {
        foreach (var property in sourceType.GetProperties(
            BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetGetMethod() == null ||
                property.GetIndexParameters().Length != 0)
            {
                continue;
            }

            var attribute =
                property.GetCustomAttribute<MapExtraPropertyAttribute>(
                    inherit: true);

            var propertyName =
                attribute?.PropertyName ?? property.Name;

            if (ignoredProperties?.Contains(propertyName) == true)
            {
                continue;
            }

            var destinationDefinition =
                destinationObjectExtension?.GetPropertyOrNull(propertyName);

            if (destinationDefinition == null)
            {
                continue;
            }

            if (attribute == null &&
                !destinationDefinition.AutoMapToNormalProperty)
            {
                continue;
            }

            var canMap = CanMapProperty(
                propertyName,
                sourceObjectExtension,
                destinationObjectExtension,
                definitionChecks,
                ignoredProperties
            );

            var usesDefaultChecks =
                definitionChecks == null ||
                definitionChecks == MappingPropertyDefinitionChecks.Null;

            if (!canMap &&
                !(usesDefaultChecks &&
                destinationDefinition.CheckPairDefinitionOnMapping != true))
            {
                continue;
            }

            var value = property.GetValue(source);

            if (value == null)
            {
                if (destinationDefinition.Type.IsValueType &&
                    Nullable.GetUnderlyingType(
                        destinationDefinition.Type) == null)
                {
                    continue;
                }
            }
            else if (!destinationDefinition.Type.IsInstanceOfType(value))
            {
                continue;
            }

            destination.SetProperty(propertyName, value);
        }
    }
    private static void MapAttributedProperties(
    IHasExtraProperties source,
    object destination,
    Type destinationType,
    ObjectExtensionInfo? sourceObjectExtension,
    ObjectExtensionInfo? destinationObjectExtension,
    MappingPropertyDefinitionChecks? definitionChecks,
    string[]? ignoredProperties)
    {
        foreach (var property in destinationType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var attribute = property.GetCustomAttribute<MapExtraPropertyAttribute>(inherit: true);

            if (attribute == null)
            {
                continue;
            }

            var propertyName = attribute.PropertyName ?? property.Name;

            if (ignoredProperties?.Contains(propertyName) == true)
            {
                continue;
            }

            if (!source.ExtraProperties.TryGetValue(propertyName, out var value))
            {
                continue;
            }

            var sourceDefinition =
                sourceObjectExtension?.GetPropertyOrNull(propertyName);

            var canMap = CanMapProperty(
                propertyName,
                sourceObjectExtension,
                destinationObjectExtension,
                definitionChecks,
                ignoredProperties
            );

            var usesDefaultChecks =
                definitionChecks == null ||
                definitionChecks == MappingPropertyDefinitionChecks.Null;

            if (canMap ||
                (usesDefaultChecks &&
                sourceDefinition != null &&
                sourceDefinition.CheckPairDefinitionOnMapping != true))
            {
                TrySetNormalProperty(destination, property, value);
            }
        }
    }
    private static void TryMapToNormalProperty(
    object destination,
    Type destinationType,
    string propertyName,
    object? value)
    {
        var property = destinationType.GetProperty(
            propertyName,
            BindingFlags.Public | BindingFlags.Instance
        );

        if (property == null ||
            property.GetCustomAttribute<MapExtraPropertyAttribute>(
                inherit: true) != null)
        {
            return;
        }

        TrySetNormalProperty(destination, property, value);
    }

    private static void TrySetNormalProperty(
    object destination,
    PropertyInfo property,
    object? value)
    {
        if (property.GetSetMethod() == null ||
            property.GetIndexParameters().Length != 0)
        {
            return;
        }

        if (value == null)
        {
            if (property.PropertyType.IsValueType &&
                Nullable.GetUnderlyingType(property.PropertyType) == null)
            {
                return;
            }
        }
        else if (!property.PropertyType.IsInstanceOfType(value))
        {
            return;
        }

        property.SetValue(destination, value);
    }

    /// <summary>
    /// Copies extra properties from the <paramref name="sourceDictionary"/> object
    /// to the <paramref name="destinationDictionary"/> object.
    ///
    /// Checks property definitions (over the <see cref="ObjectExtensionManager"/>)
    /// based on the <paramref name="definitionChecks"/> preference.
    /// </summary>
    /// <typeparam name="TSource">Source class type (for definition check)</typeparam>
    /// <typeparam name="TDestination">Destination class type (for definition check)</typeparam>
    /// <param name="sourceDictionary">The source dictionary object</param>
    /// <param name="destinationDictionary">The destination dictionary object</param>
    /// <param name="definitionChecks">
    /// Controls which properties to map.
    /// </param>
    /// <param name="ignoredProperties">Used to ignore some properties</param>
    public static void MapExtraPropertiesTo<TSource, TDestination>(
        [NotNull] Dictionary<string, object?> sourceDictionary,
        [NotNull] Dictionary<string, object?> destinationDictionary,
        MappingPropertyDefinitionChecks? definitionChecks = null,
        string[]? ignoredProperties = null)
        where TSource : IHasExtraProperties
        where TDestination : IHasExtraProperties
    {
        MapExtraPropertiesTo(
            typeof(TSource),
            typeof(TDestination),
            sourceDictionary,
            destinationDictionary,
            definitionChecks,
            ignoredProperties
        );
    }

    /// <summary>
    /// Copies extra properties from the <paramref name="sourceDictionary"/> object
    /// to the <paramref name="destinationDictionary"/> object.
    ///
    /// Checks property definitions (over the <see cref="ObjectExtensionManager"/>)
    /// based on the <paramref name="definitionChecks"/> preference.
    /// </summary>
    /// <param name="sourceType">Source type (for definition check)</param>
    /// <param name="destinationType">Destination class type (for definition check)</param>
    /// <param name="sourceDictionary">The source dictionary object</param>
    /// <param name="destinationDictionary">The destination dictionary object</param>
    /// <param name="definitionChecks">
    /// Controls which properties to map.
    /// </param>
    /// <param name="ignoredProperties">Used to ignore some properties</param>
    public static void MapExtraPropertiesTo(
        [NotNull] Type sourceType,
        [NotNull] Type destinationType,
        [NotNull] Dictionary<string, object?> sourceDictionary,
        [NotNull] Dictionary<string, object?> destinationDictionary,
        MappingPropertyDefinitionChecks? definitionChecks = null,
        string[]? ignoredProperties = null)
    {
        Check.AssignableTo<IHasExtraProperties>(sourceType, nameof(sourceType));
        Check.AssignableTo<IHasExtraProperties>(destinationType, nameof(destinationType));
        Check.NotNull(sourceDictionary, nameof(sourceDictionary));
        Check.NotNull(destinationDictionary, nameof(destinationDictionary));

        var sourceObjectExtension = ObjectExtensionManager.Instance.GetOrNull(sourceType);
        var destinationObjectExtension = ObjectExtensionManager.Instance.GetOrNull(destinationType);

        foreach (var keyValue in sourceDictionary)
        {
            if (CanMapProperty(
                keyValue.Key,
                sourceObjectExtension,
                destinationObjectExtension,
                definitionChecks,
                ignoredProperties))
            {
                destinationDictionary[keyValue.Key] = keyValue.Value;
            }
        }
    }

    public static bool CanMapProperty<TSource, TDestination>(
        [NotNull] string propertyName,
        MappingPropertyDefinitionChecks? definitionChecks = null,
        string[]? ignoredProperties = null)
    {
        return CanMapProperty(
            typeof(TSource),
            typeof(TDestination),
            propertyName,
            definitionChecks,
            ignoredProperties
        );
    }

    public static bool CanMapProperty(
        [NotNull] Type sourceType,
        [NotNull] Type destinationType,
        [NotNull] string propertyName,
        MappingPropertyDefinitionChecks? definitionChecks = null,
        string[]? ignoredProperties = null)
    {
        Check.AssignableTo<IHasExtraProperties>(sourceType, nameof(sourceType));
        Check.AssignableTo<IHasExtraProperties>(destinationType, nameof(destinationType));
        Check.NotNull(propertyName, nameof(propertyName));

        var sourceObjectExtension = ObjectExtensionManager.Instance.GetOrNull(sourceType);
        var destinationObjectExtension = ObjectExtensionManager.Instance.GetOrNull(destinationType);

        return CanMapProperty(
            propertyName,
            sourceObjectExtension,
            destinationObjectExtension,
            definitionChecks,
            ignoredProperties);
    }

    private static bool CanMapProperty(
        [NotNull] string propertyName,
        ObjectExtensionInfo? sourceObjectExtension,
        ObjectExtensionInfo? destinationObjectExtension,
        MappingPropertyDefinitionChecks? definitionChecks = null,
        string[]? ignoredProperties = null)
    {
        Check.NotNull(propertyName, nameof(propertyName));

        if (ignoredProperties != null &&
            ignoredProperties.Contains(propertyName))
        {
            return false;
        }

        if (definitionChecks != null && definitionChecks.Value != MappingPropertyDefinitionChecks.Null)
        {
            if (definitionChecks.Value.HasFlag(MappingPropertyDefinitionChecks.Source))
            {
                if (sourceObjectExtension == null)
                {
                    return false;
                }

                if (!sourceObjectExtension.HasProperty(propertyName))
                {
                    return false;
                }
            }

            if (definitionChecks.Value.HasFlag(MappingPropertyDefinitionChecks.Destination))
            {
                if (destinationObjectExtension == null)
                {
                    return false;
                }

                if (!destinationObjectExtension.HasProperty(propertyName))
                {
                    return false;
                }
            }

            return true;
        }
        else
        {
            var sourcePropertyDefinition = sourceObjectExtension?.GetPropertyOrNull(propertyName);
            var destinationPropertyDefinition = destinationObjectExtension?.GetPropertyOrNull(propertyName);

            if (sourcePropertyDefinition != null)
            {
                if (destinationPropertyDefinition != null)
                {
                    return true;
                }

                if (sourcePropertyDefinition.CheckPairDefinitionOnMapping == false)
                {
                    return true;
                }
            }
            else if (destinationPropertyDefinition != null)
            {
                if (destinationPropertyDefinition.CheckPairDefinitionOnMapping == false)
                {
                    return true;
                }
            }

            return false;
        }
    }
    public static void MapBetweenExtraAndRegularProperties<TSource, TDestination>(
    TSource source,
    TDestination destination,
    MappingPropertyDefinitionChecks? definitionChecks = null,
    string[]? ignoredProperties = null)
    {
        Check.NotNull(source, nameof(source));
        Check.NotNull(destination, nameof(destination));

        var sourceType = typeof(TSource);
        var destinationType = typeof(TDestination);

        var sourceExtension =
            ObjectExtensionManager.Instance.GetOrNull(sourceType);

        var destinationExtension =
            ObjectExtensionManager.Instance.GetOrNull(destinationType);

        if (source is IHasExtraProperties extensibleSource &&
            extensibleSource.ExtraProperties != null)
        {
            foreach (var item in extensibleSource.ExtraProperties)
            {
                if (ignoredProperties?.Contains(item.Key) == true)
                {
                    continue;
                }

                var definition =
                    sourceExtension?.GetPropertyOrNull(item.Key);

                if (definition?.AutoMapToNormalProperty != true)
                {
                    continue;
                }

                var canMap = CanMapProperty(
                    item.Key,
                    sourceExtension,
                    destinationExtension,
                    definitionChecks,
                    ignoredProperties
                );

                var usesDefaultChecks =
                    definitionChecks == null ||
                    definitionChecks == MappingPropertyDefinitionChecks.Null;

                if (canMap ||
                    (usesDefaultChecks &&
                    definition.CheckPairDefinitionOnMapping != true))
                {
                    TryMapToNormalProperty(
                        destination!,
                        destinationType,
                        item.Key,
                        item.Value
                    );
                }
            }

            MapAttributedProperties(
                extensibleSource,
                destination!,
                destinationType,
                sourceExtension,
                destinationExtension,
                definitionChecks,
                ignoredProperties
            );
        }

        if (destination is IHasExtraProperties extensibleDestination &&
            extensibleDestination.ExtraProperties != null)
        {
            MapNormalPropertiesToExtraProperties(
                source!,
                extensibleDestination,
                sourceType,
                sourceExtension,
                destinationExtension,
                definitionChecks,
                ignoredProperties
            );
        }
    }
}
