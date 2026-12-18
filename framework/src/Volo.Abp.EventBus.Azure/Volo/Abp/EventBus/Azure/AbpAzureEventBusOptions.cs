using System.Collections.Generic;

namespace Volo.Abp.EventBus.Azure;

public class AbpAzureEventBusOptions
{
    public string? ConnectionName { get; set; }

    public string SubscriberName { get; set; } = default!;

    public string TopicName { get; set; } = default!;

    public bool IsServiceBusDisabled { get; set; }

    /// <summary>
    /// Additional topics to subscribe to, besides <see cref="TopicName"/>.
    /// <see cref="AzureEventBusTopicOptions.SubscriberName"/> and <see cref="AzureEventBusTopicOptions.ConnectionName"/>
    /// fall back to <see cref="SubscriberName"/> and <see cref="ConnectionName"/> when not set.
    /// </summary>
    public List<AzureEventBusTopicOptions> Topics { get; set; } = new();

    /// <summary>
    /// Maps an event name to the topic it should be published to.
    /// Events without an entry are published to <see cref="TopicName"/>.
    /// </summary>
    public Dictionary<string, string> EventTopicMap { get; set; } = new();
}

public class AzureEventBusTopicOptions
{
    public string TopicName { get; set; } = default!;

    public string? SubscriberName { get; set; }

    public string? ConnectionName { get; set; }
}
