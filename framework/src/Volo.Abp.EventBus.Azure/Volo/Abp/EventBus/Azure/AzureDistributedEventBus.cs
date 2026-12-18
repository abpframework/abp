using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.AzureServiceBus;
using Volo.Abp.EventBus.Local;
using Volo.Abp.Guids;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Threading;
using Volo.Abp.Timing;
using Volo.Abp.Tracing;
using Volo.Abp.Uow;

namespace Volo.Abp.EventBus.Azure;

[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(IDistributedEventBus), typeof(AzureDistributedEventBus))]
public class AzureDistributedEventBus : DistributedEventBusBase, ISingletonDependency
{
    protected AbpAzureEventBusOptions Options { get; }
    protected IAzureServiceBusMessageConsumerFactory MessageConsumerFactory { get; }
    protected IPublisherPool PublisherPool { get; }
    protected IAzureServiceBusSerializer Serializer { get; }
    protected ConcurrentDictionary<Type, List<IEventHandlerFactory>> HandlerFactories { get; }
    protected ConcurrentDictionary<string, Type> EventTypes  { get; }
    protected ConcurrentDictionary<string, List<IEventHandlerFactory>> DynamicHandlerFactories { get; }
    protected IAzureServiceBusMessageConsumer Consumer { get; private set; } = default!;

    protected List<IAzureServiceBusMessageConsumer> Consumers { get; private set; } = new();

    public AzureDistributedEventBus(
        IServiceScopeFactory serviceScopeFactory,
        ICurrentTenant currentTenant,
        IUnitOfWorkManager unitOfWorkManager,
        IOptions<AbpDistributedEventBusOptions> abpDistributedEventBusOptions,
        IGuidGenerator guidGenerator,
        IClock clock,
        IOptions<AbpAzureEventBusOptions> abpAzureEventBusOptions,
        IAzureServiceBusSerializer serializer,
        IAzureServiceBusMessageConsumerFactory messageConsumerFactory,
        IPublisherPool publisherPool,
        IEventHandlerInvoker eventHandlerInvoker,
        ILocalEventBus localEventBus,
        ICorrelationIdProvider correlationIdProvider)
        : base(serviceScopeFactory,
            currentTenant,
            unitOfWorkManager,
            abpDistributedEventBusOptions,
            guidGenerator,
            clock,
            eventHandlerInvoker,
            localEventBus,
            correlationIdProvider)
    {
        Options = abpAzureEventBusOptions.Value;
        Serializer = serializer;
        MessageConsumerFactory = messageConsumerFactory;
        PublisherPool = publisherPool;
        HandlerFactories = new ConcurrentDictionary<Type, List<IEventHandlerFactory>>();
        EventTypes = new ConcurrentDictionary<string, Type>();
        DynamicHandlerFactories = new ConcurrentDictionary<string, List<IEventHandlerFactory>>();
    }

    /// <summary>
    /// Subscribes the handlers and starts consuming. The consumers create their subscriptions in the background,
    /// so use <see cref="InitializeAsync"/> to create the subscriptions of <see cref="AbpAzureEventBusOptions.Topics"/> before consuming.
    /// </summary>
    public void Initialize()
    {
        var topics = GetTopicOptions();
        SubscribeHandlers(topics);
        StartConsuming(topics);
    }

    public virtual async Task InitializeAsync()
    {
        var topics = GetTopicOptions();
        SubscribeHandlers(topics);

        if (Options.Topics.Any())
        {
            // A handler of one topic can publish to another topic, and a topic doesn't keep the messages
            // for a subscription created later, so create all the subscriptions before consuming.
            await SetupSubscriptionsAsync();
        }

        StartConsuming(topics);
    }

    protected virtual void SubscribeHandlers(List<AzureEventBusTopicOptions> topics)
    {
        Consumer = CreateMessageConsumer(topics[0]);

        // The inbox may already be processing, and it marks the events whose handlers aren't subscribed yet as processed,
        // so subscribe them before anything that takes time.
        SubscribeHandlers(AbpDistributedEventBusOptions.Handlers);
    }

    protected virtual void StartConsuming(List<AzureEventBusTopicOptions> topics)
    {
        Consumers = topics
            .Skip(1)
            .Select(CreateMessageConsumer)
            .Prepend(Consumer)
            .ToList();

        // The consumers start processing once a callback is registered, so register it after the handlers are subscribed.
        for (var i = 0; i < Consumers.Count; i++)
        {
            var inboxSource = GetInboxSource(topics[i], topics[0]);
            Consumers[i].OnMessageReceived(message => ProcessEventAsync(message, inboxSource));
        }
    }

    protected virtual IAzureServiceBusMessageConsumer CreateMessageConsumer(AzureEventBusTopicOptions topicOptions)
    {
        return MessageConsumerFactory.CreateMessageConsumer(
            topicOptions.TopicName,
            topicOptions.SubscriberName!,
            topicOptions.ConnectionName);
    }

    /// <summary>
    /// Resolves the topic of every event in <see cref="AbpAzureEventBusOptions.EventTopicMap"/>,
    /// so a wrong mapping fails on startup instead of on the first publish.
    /// </summary>
    public virtual void ValidateEventTopicMap()
    {
        foreach (var eventName in Options.EventTopicMap.Keys)
        {
            GetTopicOptionsForEvent(eventName);
        }
    }

    /// <summary>
    /// Creates the subscriptions of all the topics this bus subscribes to, if they don't exist.
    /// A topic doesn't keep the messages for a subscription created later, so this should be done before anything is published.
    /// </summary>
    public virtual async Task SetupSubscriptionsAsync()
    {
        await using (var scope = ServiceScopeFactory.CreateAsyncScope())
        {
            // The processors are created and cached in the pool, so the consumers don't check the subscriptions again when they start.
            var processorPool = scope.ServiceProvider.GetRequiredService<IProcessorPool>();
            foreach (var topicOptions in GetTopicOptions())
            {
                await processorPool.GetAsync(
                    topicOptions.SubscriberName!,
                    topicOptions.TopicName,
                    topicOptions.ConnectionName ?? AzureServiceBusConnections.DefaultConnectionName);
            }
        }
    }

    /// <summary>
    /// Messages of different topics can have the same message id, so the inbox needs to know where a message comes from.
    /// Returns null for the default topic, whose messages keep their message id in the inbox.
    /// </summary>
    protected virtual string? GetInboxSource(AzureEventBusTopicOptions topicOptions, AzureEventBusTopicOptions defaultTopicOptions)
    {
        if (IsSameTopic(topicOptions.TopicName, defaultTopicOptions.TopicName) &&
            IsSameConnection(topicOptions.ConnectionName, defaultTopicOptions.ConnectionName))
        {
            return null;
        }

        var connectionName = topicOptions.ConnectionName ?? AzureServiceBusConnections.DefaultConnectionName;
        var topicName = topicOptions.TopicName.ToLowerInvariant();
        return $"{connectionName.Length}:{connectionName}{topicName.Length}:{topicName}";
    }

    /// <summary>
    /// Creates a fixed-length inbox message id for a message of an additional topic.
    /// It is longer than the 128 characters a Service Bus message id can have, so it never equals a message id of the default topic.
    /// </summary>
    protected virtual string CreateInboxMessageId(string inboxSource, string messageId)
    {
        return "azure-topic:" + $"{inboxSource}{messageId.Length}:{messageId}".ToSha512();
    }

    /// <summary>
    /// Returns the topics this bus subscribes to: the default topic from
    /// <see cref="AbpAzureEventBusOptions.TopicName"/> and every topic in <see cref="AbpAzureEventBusOptions.Topics"/>.
    /// </summary>
    protected virtual List<AzureEventBusTopicOptions> GetTopicOptions()
    {
        var topics = new List<AzureEventBusTopicOptions>();
        var addedTopics = new HashSet<(string TopicName, string? SubscriberName, string ConnectionName)>();

        foreach (var topicOptions in Options.Topics.Select(NormalizeTopicOptions).Prepend(GetDefaultTopicOptions()))
        {
            var connectionName = topicOptions.ConnectionName ?? AzureServiceBusConnections.DefaultConnectionName;
            if (addedTopics.Add((topicOptions.TopicName.ToLowerInvariant(), topicOptions.SubscriberName?.ToLowerInvariant(), connectionName)))
            {
                topics.Add(topicOptions);
            }
        }

        return topics;
    }

    /// <summary>
    /// Resolves the topic an event should be published to: the entry in
    /// <see cref="AbpAzureEventBusOptions.EventTopicMap"/> when the event has one,
    /// otherwise the default topic from <see cref="AbpAzureEventBusOptions.TopicName"/>.
    /// </summary>
    protected virtual AzureEventBusTopicOptions GetTopicOptionsForEvent(string eventName)
    {
        if (!Options.EventTopicMap.TryGetValue(eventName, out var topicName))
        {
            return GetDefaultTopicOptions();
        }

        if (topicName.IsNullOrWhiteSpace())
        {
            throw new AbpException(
                $"The topic mapped for the event '{eventName}' in {nameof(AbpAzureEventBusOptions)}.{nameof(AbpAzureEventBusOptions.EventTopicMap)} is empty.");
        }

        var mappedTopicOptions = NormalizeTopicOptions(new AzureEventBusTopicOptions { TopicName = topicName });

        var topicOptions = Options.Topics
            .Select(NormalizeTopicOptions)
            .Prepend(GetDefaultTopicOptions())
            .Where(t => IsSameTopic(t.TopicName, mappedTopicOptions.TopicName))
            .ToList();

        if (topicOptions.Select(t => t.ConnectionName ?? AzureServiceBusConnections.DefaultConnectionName).Distinct().Count() > 1)
        {
            throw new AbpException(
                $"The topic '{topicName}' mapped for the event '{eventName}' is configured with more than one connection in {nameof(AbpAzureEventBusOptions)}.");
        }

        if (topicOptions.Any())
        {
            return topicOptions[0];
        }

        return mappedTopicOptions;
    }

    protected virtual AzureEventBusTopicOptions GetDefaultTopicOptions()
    {
        return NormalizeTopicOptions(new AzureEventBusTopicOptions { TopicName = Options.TopicName });
    }

    protected virtual AzureEventBusTopicOptions NormalizeTopicOptions(AzureEventBusTopicOptions topicOptions)
    {
        return new AzureEventBusTopicOptions
        {
            TopicName = topicOptions.TopicName,
            SubscriberName = topicOptions.SubscriberName ?? Options.SubscriberName,
            ConnectionName = topicOptions.ConnectionName ?? Options.ConnectionName
        };
    }

    /// <summary>
    /// Service Bus entity names are case-insensitive.
    /// </summary>
    protected virtual bool IsSameTopic(string topicName1, string topicName2)
    {
        return string.Equals(topicName1, topicName2, StringComparison.OrdinalIgnoreCase);
    }

    protected virtual bool IsSameConnection(string? connectionName1, string? connectionName2)
    {
        return (connectionName1 ?? AzureServiceBusConnections.DefaultConnectionName) ==
               (connectionName2 ?? AzureServiceBusConnections.DefaultConnectionName);
    }

    private async Task ProcessEventAsync(ServiceBusReceivedMessage message, string? inboxSource)
    {
        var eventName = message.Subject;
        if (eventName == null)
        {
            return;
        }

        var eventType = EventTypes.GetOrDefault(eventName);
        object eventData;
        Guid? tenantId = null;

        if (eventType != null)
        {
            eventData = Serializer.Deserialize(message.Body.ToArray(), eventType);
        }
        else if (DynamicHandlerFactories.ContainsKey(eventName))
        {
            var rawBytes = message.Body.ToArray();
            tenantId = GetTenantIdFromMessage(message);
            eventData = CreateDynamicEventData(eventName, Serializer.Deserialize<object>(rawBytes), tenantId);
            eventType = typeof(DynamicEventData);
        }
        else
        {
            return;
        }

        var inboxMessageId = inboxSource == null || message.MessageId.IsNullOrEmpty() || AbpDistributedEventBusOptions.Inboxes.Count <= 0
            ? message.MessageId
            : CreateInboxMessageId(inboxSource, message.MessageId);
        if (await AddToInboxAsync(inboxMessageId, eventName, eventType, eventData, message.CorrelationId, tenantId))
        {
            return;
        }

        using (CorrelationIdProvider.Change(message.CorrelationId))
        {
            await TriggerHandlersDirectAsync(eventType, eventData);
        }
    }

    public override IDisposable Subscribe(Type eventType, IEventHandlerFactory factory)
    {
        var handlerFactories = GetOrCreateHandlerFactories(eventType);

        var added = handlerFactories.Locking(factories =>
        {
            if (factory.IsInFactories(factories))
            {
                return false;
            }

            factories.Add(factory);
            return true;
        });

        if (!added)
        {
            return NullDisposable.Instance;
        }

        return new EventHandlerFactoryUnregistrar(this, eventType, factory);
    }

    /// <inheritdoc/>
    public override IDisposable Subscribe(string eventName, IEventHandlerFactory handler)
    {
        var handlerFactories = GetOrCreateDynamicHandlerFactories(eventName);

        var added = handlerFactories.Locking(factories =>
        {
            if (handler.IsInFactories(factories))
            {
                return false;
            }

            factories.Add(handler);
            return true;
        });

        if (!added)
        {
            return NullDisposable.Instance;
        }

        return new DynamicEventHandlerFactoryUnregistrar(this, eventName, handler);
    }

    public override void Unsubscribe<TEvent>(Func<TEvent, Task> action)
    {
        Check.NotNull(action, nameof(action));

        GetOrCreateHandlerFactories(typeof(TEvent))
            .Locking(factories =>
            {
                factories.RemoveAll(
                    factory =>
                    {
                        var singleInstanceFactory = factory as SingleInstanceHandlerFactory;
                        if (singleInstanceFactory == null)
                        {
                            return false;
                        }

                        var actionHandler = singleInstanceFactory.HandlerInstance as ActionEventHandler<TEvent>;
                        if (actionHandler == null)
                        {
                            return false;
                        }

                        return actionHandler.Action == action;
                    });
            });
    }

    public override void Unsubscribe(Type eventType, IEventHandler handler)
    {
        GetOrCreateHandlerFactories(eventType)
            .Locking(factories =>
            {
                factories.RemoveAll(
                    factory =>
                        factory is SingleInstanceHandlerFactory handlerFactory &&
                        handlerFactory.HandlerInstance == handler
                );
            });
    }

    public override void Unsubscribe(Type eventType, IEventHandlerFactory factory)
    {
        GetOrCreateHandlerFactories(eventType)
            .Locking(factories => factories.Remove(factory));
    }

    /// <inheritdoc/>
    public override void UnsubscribeAll(Type eventType)
    {
        GetOrCreateHandlerFactories(eventType)
            .Locking(factories => factories.Clear());
    }

    /// <inheritdoc/>
    public override Task PublishAsync(string eventName, object eventData, bool onUnitOfWorkComplete = true)
    {
        var eventType = EventTypes.GetOrDefault(eventName);
        var dynamicEventData = CreateDynamicEventDataForPublishing(eventName, eventData);

        if (eventType != null)
        {
            return PublishAsync(eventType, ConvertDynamicEventData(dynamicEventData.Data, eventType), onUnitOfWorkComplete);
        }

        return PublishAsync(typeof(DynamicEventData), dynamicEventData, onUnitOfWorkComplete);
    }

    protected async override Task PublishToEventBusAsync(Type eventType, object eventData)
    {
        var (eventName, resolvedData) = ResolveEventForPublishing(eventType, eventData);
        await PublishAsync(eventName, resolvedData, GetTenantIdToPropagate(eventType, eventData));
    }

    protected override void AddToUnitOfWork(IUnitOfWork unitOfWork, UnitOfWorkEventRecord eventRecord)
    {
        unitOfWork.AddOrReplaceDistributedEvent(eventRecord);
    }

    public async override Task PublishFromOutboxAsync(OutgoingEventInfo outgoingEvent, OutboxConfig outboxConfig)
    {
        await PublishAsync(outgoingEvent.EventName, outgoingEvent.EventData, outgoingEvent.GetCorrelationId(), outgoingEvent.Id, outgoingEvent.GetTenantId());

        using (CorrelationIdProvider.Change(outgoingEvent.GetCorrelationId()))
        {
            await TriggerDistributedEventSentAsync(new DistributedEventSent()
            {
                Source = DistributedEventSource.Outbox,
                EventName = outgoingEvent.EventName,
                EventData = outgoingEvent.EventData
            });
        }
    }

    public async override Task PublishManyFromOutboxAsync(IEnumerable<OutgoingEventInfo> outgoingEvents, OutboxConfig outboxConfig)
    {
        var outgoingEventArray =  outgoingEvents.ToArray();

        // A ServiceBusMessageBatch belongs to one publisher (one topic), so
        // group the events by their resolved topic and send one batch per topic.
        var topicsByEventName = new Dictionary<string, AzureEventBusTopicOptions>();
        var eventsByTopic = outgoingEventArray
            .Select(outgoingEvent => (Event: outgoingEvent, Topic: topicsByEventName.GetOrAdd(outgoingEvent.EventName, GetTopicOptionsForEvent)))
            .GroupBy(x => (
                TopicName: x.Topic.TopicName.ToLowerInvariant(),
                ConnectionName: x.Topic.ConnectionName ?? AzureServiceBusConnections.DefaultConnectionName));

        var batches = new List<(ServiceBusSender Publisher, ServiceBusMessageBatch MessageBatch, OutgoingEventInfo[] Events)>();
        try
        {
            // Fill all the batches before sending any of them, so an event that doesn't fit doesn't leave the other topics published.
            foreach (var topicGroup in eventsByTopic)
            {
                var topicOptions = topicGroup.First().Topic;
                var publisher = await PublisherPool.GetAsync(
                    topicOptions.TopicName,
                    topicOptions.ConnectionName);

                var messageBatch = await publisher.CreateMessageBatchAsync();
                var events = topicGroup.Select(x => x.Event).ToArray();
                batches.Add((publisher, messageBatch, events));

                foreach (var outgoingEvent in events)
                {
                    var message = new ServiceBusMessage(outgoingEvent.EventData) { Subject = outgoingEvent.EventName };

                    if (message.MessageId.IsNullOrWhiteSpace())
                    {
                        message.MessageId = outgoingEvent.Id.ToString();
                    }

                    message.CorrelationId = outgoingEvent.GetCorrelationId();
                    SetTenantIdProperty(message, outgoingEvent.GetTenantId());

                    if (!messageBatch.TryAddMessage(message))
                    {
                        throw new AbpException(
                            "The message is too large to fit in the batch. Set AbpEventBusBoxesOptions.OutboxWaitingEventMaxCount to reduce the number");
                    }
                }
            }

            foreach (var (publisher, messageBatch, events) in batches)
            {
                await publisher.SendMessagesAsync(messageBatch);

                foreach (var outgoingEvent in events)
                {
                    using (CorrelationIdProvider.Change(outgoingEvent.GetCorrelationId()))
                    {
                        await TriggerDistributedEventSentAsync(new DistributedEventSent()
                        {
                            Source = DistributedEventSource.Outbox,
                            EventName = outgoingEvent.EventName,
                            EventData = outgoingEvent.EventData
                        });
                    }
                }
            }
        }
        finally
        {
            foreach (var batch in batches)
            {
                batch.MessageBatch.Dispose();
            }
        }
    }

    public async override Task ProcessFromInboxAsync(IncomingEventInfo incomingEvent, InboxConfig inboxConfig)
    {
        var eventType = EventTypes.GetOrDefault(incomingEvent.EventName);
        object eventData;

        if (eventType != null)
        {
            eventData = Serializer.Deserialize(incomingEvent.EventData, eventType);
        }
        else if (DynamicHandlerFactories.ContainsKey(incomingEvent.EventName))
        {
            eventData = CreateDynamicEventData(incomingEvent, Serializer.Deserialize<object>(incomingEvent.EventData));
            eventType = typeof(DynamicEventData);
        }
        else
        {
            return;
        }
        var exceptions = new List<Exception>();
        using (CorrelationIdProvider.Change(incomingEvent.GetCorrelationId()))
        {
            await TriggerHandlersFromInboxAsync(eventType, eventData, exceptions, inboxConfig);
        }
        if (exceptions.Any())
        {
            ThrowOriginalExceptions(eventType, exceptions);
        }
    }

    protected override byte[] Serialize(object eventData)
    {
        return Serializer.Serialize(eventData);
    }

    protected virtual Task PublishAsync(string eventName, object eventData, Guid? tenantId = null)
    {
        var body = Serializer.Serialize(eventData);

        return PublishAsync(eventName, body, CorrelationIdProvider.Get(), null, tenantId);
    }

    protected virtual void SetTenantIdProperty(ServiceBusMessage message, Guid? tenantId)
    {
        if (tenantId == null)
        {
            return;
        }

        message.ApplicationProperties[EventBusConsts.TenantIdHeaderName] = tenantId.Value.ToString();
    }

    protected virtual Guid? GetTenantIdFromMessage(ServiceBusReceivedMessage message)
    {
        return message.ApplicationProperties.TryGetValue(EventBusConsts.TenantIdHeaderName, out var value)
            ? EventBusTenantIdHelper.Parse(value?.ToString())
            : null;
    }

    protected virtual async Task PublishAsync(
        string eventName,
        byte[] body,
        string? correlationId,
        Guid? eventId,
        Guid? tenantId = null)
    {
        var message = new ServiceBusMessage(body)
        {
            Subject = eventName
        };

        if (message.MessageId.IsNullOrWhiteSpace())
        {
            message.MessageId = (eventId ?? GuidGenerator.Create()).ToString("N");
        }

        message.CorrelationId = correlationId;
        SetTenantIdProperty(message, tenantId);

        var topicOptions = GetTopicOptionsForEvent(eventName);

        var publisher = await PublisherPool.GetAsync(
            topicOptions.TopicName,
            topicOptions.ConnectionName);

        await publisher.SendMessageAsync(message);
    }

    protected override Task OnAddToOutboxAsync(string eventName, Type eventType, object eventData)
    {
        if (typeof(DynamicEventData) != eventType)
        {
            EventTypes.GetOrAdd(eventName, eventType);
        }
        return base.OnAddToOutboxAsync(eventName, eventType, eventData);
    }

    private List<IEventHandlerFactory> GetOrCreateHandlerFactories(Type eventType)
    {
        return HandlerFactories.GetOrAdd(
            eventType,
            type =>
            {
                var eventName = EventNameAttribute.GetNameOrDefault(type);
                EventTypes.GetOrAdd(eventName, eventType);
                return new List<IEventHandlerFactory>();
            }
        );
    }

    protected override IEnumerable<EventTypeWithEventHandlerFactories> GetHandlerFactories(Type eventType)
    {
        var handlerFactoryList = new List<EventTypeWithEventHandlerFactories>();
        var eventNames = EventTypes.Where(x => ShouldTriggerEventForHandler(eventType, x.Value)).Select(x => x.Key).ToList();

        foreach (var handlerFactory in HandlerFactories.Where(hf => ShouldTriggerEventForHandler(eventType, hf.Key)))
        {
            handlerFactoryList.Add(new EventTypeWithEventHandlerFactories(handlerFactory.Key, handlerFactory.Value.Locking(factories => factories.ToList())));
        }

        foreach (var handlerFactory in DynamicHandlerFactories.Where(aehf => eventNames.Contains(aehf.Key)))
        {
            handlerFactoryList.Add(new EventTypeWithEventHandlerFactories(typeof(DynamicEventData), handlerFactory.Value.Locking(factories => factories.ToList())));
        }

        return handlerFactoryList.ToArray();
    }

    protected override Type? GetEventTypeByEventName(string eventName)
    {
        return EventTypes.GetOrDefault(eventName);
    }

    /// <inheritdoc/>
    public override void Unsubscribe(string eventName, IEventHandlerFactory factory)
    {
        GetOrCreateDynamicHandlerFactories(eventName)
            .Locking(factories => factories.Remove(factory));
    }

    /// <inheritdoc/>
    public override void Unsubscribe(string eventName, IEventHandler handler)
    {
        GetOrCreateDynamicHandlerFactories(eventName)
            .Locking(factories =>
            {
                factories.RemoveAll(
                    factory =>
                        factory is SingleInstanceHandlerFactory singleFactory &&
                        singleFactory.HandlerInstance == handler
                );
            });
    }

    /// <inheritdoc/>
    public override void UnsubscribeAll(string eventName)
    {
        GetOrCreateDynamicHandlerFactories(eventName)
            .Locking(factories => factories.Clear());
    }

    protected override IEnumerable<EventTypeWithEventHandlerFactories> GetDynamicHandlerFactories(string eventName)
    {
        var eventType = GetEventTypeByEventName(eventName);
        if (eventType != null)
        {
            return GetHandlerFactories(eventType);
        }

        var result = new List<EventTypeWithEventHandlerFactories>();

        foreach (var handlerFactory in DynamicHandlerFactories.Where(hf => hf.Key == eventName))
        {
            result.Add(new EventTypeWithEventHandlerFactories(typeof(DynamicEventData), handlerFactory.Value.Locking(factories => factories.ToList())));
        }

        return result;
    }

    private List<IEventHandlerFactory> GetOrCreateDynamicHandlerFactories(string eventName)
    {
        return DynamicHandlerFactories.GetOrAdd(eventName, _ => new List<IEventHandlerFactory>());
    }

    private static bool ShouldTriggerEventForHandler(Type targetEventType, Type handlerEventType)
    {
        return handlerEventType == targetEventType || handlerEventType.IsAssignableFrom(targetEventType);
    }
}
