using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Volo.Abp.AzureServiceBus;

namespace Volo.Abp.EventBus.Azure;

/// <summary>
/// Validates <see cref="AbpAzureEventBusOptions.Topics"/> and <see cref="AbpAzureEventBusOptions.EventTopicMap"/>.
/// The options of an application that doesn't use them are not validated, as before.
/// </summary>
public class AbpAzureEventBusOptionsValidator : IValidateOptions<AbpAzureEventBusOptions>
{
    protected IServiceProvider ServiceProvider { get; }

    public AbpAzureEventBusOptionsValidator(IServiceProvider serviceProvider)
    {
        ServiceProvider = serviceProvider;
    }

    public virtual ValidateOptionsResult Validate(string? name, AbpAzureEventBusOptions options)
    {
        if (!options.Topics.Any() && !options.EventTopicMap.Any())
        {
            return ValidateOptionsResult.Success;
        }

        var failures = new List<string>();

        if (options.TopicName.IsNullOrWhiteSpace())
        {
            failures.Add($"{nameof(AbpAzureEventBusOptions)}.{nameof(AbpAzureEventBusOptions.TopicName)} is empty.");
        }

        for (var i = 0; i < options.Topics.Count; i++)
        {
            if (options.Topics[i].TopicName.IsNullOrWhiteSpace())
            {
                failures.Add($"The {nameof(AzureEventBusTopicOptions.TopicName)} of {nameof(AbpAzureEventBusOptions)}.{nameof(AbpAzureEventBusOptions.Topics)}[{i}] is empty.");
            }
        }

        failures.AddRange(ValidateConnections(options));

        return failures.Any() ? ValidateOptionsResult.Fail(failures) : ValidateOptionsResult.Success;
    }

    protected virtual IEnumerable<string> ValidateConnections(AbpAzureEventBusOptions options)
    {
        // The built-in connection pool falls back to the default connection for an unknown connection name,
        // which would silently use another namespace. A custom connection pool may resolve the names in another way.
        if (ServiceProvider.GetRequiredService<IConnectionPool>() is not ConnectionPool)
        {
            yield break;
        }

        var connections = ServiceProvider.GetRequiredService<IOptions<AbpAzureServiceBusOptions>>().Value.Connections;
        var connectionNames = options.Topics
            .Select(topic => topic.ConnectionName ?? options.ConnectionName)
            .Prepend(options.ConnectionName)
            .Where(connectionName => connectionName != null)
            .Distinct();

        foreach (var connectionName in connectionNames)
        {
            if (!connections.ContainsKey(connectionName!))
            {
                yield return $"The connection '{connectionName}' used by {nameof(AbpAzureEventBusOptions)} is not configured in {nameof(AbpAzureServiceBusOptions)}.{nameof(AbpAzureServiceBusOptions.Connections)}.";
            }
        }
    }
}
