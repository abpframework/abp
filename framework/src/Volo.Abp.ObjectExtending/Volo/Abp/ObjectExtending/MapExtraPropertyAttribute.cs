using System;

namespace Volo.Abp.ObjectExtending;

[AttributeUsage(
    AttributeTargets.Property,
    AllowMultiple = false,
    Inherited = true)]
public sealed class MapExtraPropertyAttribute : Attribute
{
    public string? PropertyName { get; }

    public MapExtraPropertyAttribute()
    {
    }

    public MapExtraPropertyAttribute(string propertyName)
    {
        if (string.IsNullOrWhiteSpace(propertyName))
        {
            throw new ArgumentException(
                "Property name cannot be empty.",
                nameof(propertyName)
            );
        }

        PropertyName = propertyName;
    }
}