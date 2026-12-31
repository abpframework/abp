using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Azure;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Volo.Abp.AzureServiceBus;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.EventBus.Local;
using Volo.Abp.Guids;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Threading;
using Volo.Abp.Timing;
using Volo.Abp.Tracing;
using Volo.Abp.Uow;
using Shouldly;
using Xunit;

namespace Volo.Abp.EventBus.Azure;

public class AzureDistributedEventBus_Tests
{
    private readonly IAzureServiceBusMessageConsumerFactory _consumerFactory;
    private readonly IPublisherPool _publisherPool;
    private readonly TestableAzureDistributedEventBus _bus;
    private readonly AbpAzureEventBusOptions _options;
    private readonly AbpDistributedEventBusOptions _distributedEventBusOptions;
    private readonly ILocalEventBus _localEventBus;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IConnectionPool _connectionPool;
    private readonly ServiceBusAdministrationClient _administrationClient;

    public AzureDistributedEventBus_Tests()
    {
        _options = new AbpAzureEventBusOptions
        {
            ConnectionName = "Default",
            SubscriberName = "DefaultSubscriber",
            TopicName = "DefaultTopic"
        };

        _distributedEventBusOptions = new AbpDistributedEventBusOptions();
        _localEventBus = Substitute.For<ILocalEventBus>();
        _serviceScopeFactory = Substitute.For<IServiceScopeFactory>();
        _administrationClient = Substitute.For<ServiceBusAdministrationClient>();
        _administrationClient.TopicExistsAsync(Arg.Any<string>())
            .Returns(Response.FromValue(true, Substitute.For<Response>()));
        _administrationClient.SubscriptionExistsAsync(Arg.Any<string>(), Arg.Any<string>())
            .Returns(Response.FromValue(true, Substitute.For<Response>()));
        _connectionPool = Substitute.For<IConnectionPool>();
        _connectionPool.GetAdministrationClient(Arg.Any<string>()).Returns(_administrationClient);
        _serviceScopeFactory.CreateScope().ServiceProvider.GetService(typeof(IConnectionPool)).Returns(_connectionPool);
        _serviceScopeFactory.CreateScope().ServiceProvider.GetService(typeof(IProcessorPool)).Returns(Substitute.For<IProcessorPool>());

        _consumerFactory = Substitute.For<IAzureServiceBusMessageConsumerFactory>();
        _consumerFactory.CreateMessageConsumer(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(_ => Substitute.For<IAzureServiceBusMessageConsumer>());

        _publisherPool = Substitute.For<IPublisherPool>();

        _bus = new TestableAzureDistributedEventBus(
            _serviceScopeFactory,
            Substitute.For<ICurrentTenant>(),
            Substitute.For<IUnitOfWorkManager>(),
            Microsoft.Extensions.Options.Options.Create(_distributedEventBusOptions),
            Substitute.For<IGuidGenerator>(),
            Substitute.For<IClock>(),
            Microsoft.Extensions.Options.Options.Create(_options),
            Substitute.For<IAzureServiceBusSerializer>(),
            _consumerFactory,
            _publisherPool,
            Substitute.For<IEventHandlerInvoker>(),
            _localEventBus,
            Substitute.For<ICorrelationIdProvider>());
    }

    [Fact]
    public void Initialize_WithDefaultOptions_CreatesSingleConsumer()
    {
        _bus.Initialize();

        _consumerFactory.Received(1).CreateMessageConsumer(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
        _consumerFactory.Received(1).CreateMessageConsumer("DefaultTopic", "DefaultSubscriber", "Default");
    }

    [Fact]
    public async Task WithoutConnectionName_PassesNullConnectionNameAsBefore()
    {
        _options.ConnectionName = null;
        var sender = Substitute.For<ServiceBusSender>();
        _publisherPool.GetAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(sender);

        _bus.Initialize();
        await _bus.PublishMessageAsync("SomethingElse", new byte[] { 1 });

        _consumerFactory.Received(1).CreateMessageConsumer("DefaultTopic", "DefaultSubscriber", null);
        await _publisherPool.Received(1).GetAsync("DefaultTopic", null);
    }

    [Fact]
    public void Initialize_WithDefaultTopicAndExplicitDefaultConnection_DoesNotCreateDuplicateConsumer()
    {
        _options.ConnectionName = null;
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "DefaultTopic", ConnectionName = "Default" }
        };

        _bus.Initialize();

        _consumerFactory.Received(1).CreateMessageConsumer(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public void Initialize_WithMultipleTopics_CreatesOneConsumerPerTopic()
    {
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "Orders", SubscriberName = "OrdersSub", ConnectionName = "Conn1" },
            new() { TopicName = "Payments", SubscriberName = "PaymentsSub", ConnectionName = "Conn2" }
        };

        _bus.Initialize();

        _consumerFactory.Received(1).CreateMessageConsumer("DefaultTopic", "DefaultSubscriber", "Default");
        _consumerFactory.Received(1).CreateMessageConsumer("Orders", "OrdersSub", "Conn1");
        _consumerFactory.Received(1).CreateMessageConsumer("Payments", "PaymentsSub", "Conn2");
    }

    [Fact]
    public void Initialize_WithDefaultTopicInTopics_DoesNotCreateDuplicateConsumer()
    {
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "DefaultTopic" }
        };

        _bus.Initialize();

        _consumerFactory.Received(1).CreateMessageConsumer(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public void Initialize_WithTopicWithoutSubscriberAndConnection_UsesDefaults()
    {
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "Orders" }
        };

        _bus.Initialize();

        _consumerFactory.Received(1).CreateMessageConsumer("Orders", "DefaultSubscriber", "Default");
    }

    [Fact]
    public void Initialize_AssignsTheConsumerBeforeSubscribingHandlers()
    {
        _distributedEventBusOptions.Handlers.Add<OrderCreatedHandler>();
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "Orders" }
        };

        _bus.Initialize();

        _bus.ConsumerAssignedOnSubscribe.ShouldBe(new[] { true });
    }

    [Fact]
    public void Initialize_RegistersCallbacksAfterHandlersAreSubscribed()
    {
        _distributedEventBusOptions.Handlers.Add<OrderCreatedHandler>();
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "Orders" }
        };

        var subscribedHandlerCounts = new List<int>();
        _consumerFactory.CreateMessageConsumer(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(callInfo =>
            {
                var consumer = Substitute.For<IAzureServiceBusMessageConsumer>();
                consumer
                    .When(x => x.OnMessageReceived(Arg.Any<Func<ServiceBusReceivedMessage, Task>>()))
                    .Do(_ => subscribedHandlerCounts.Add(_bus.GetHandlerFactoryCount(typeof(OrderCreatedEto))));
                return consumer;
            });

        _bus.Initialize();

        subscribedHandlerCounts.ShouldBe(new[] { 1, 1 });
    }

    [Fact]
    public async Task PublishAsync_WithMappedEvent_PublishesToMappedTopic()
    {
        _options.EventTopicMap["OrderCreated"] = "Orders";
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "Orders", SubscriberName = "OrdersSub", ConnectionName = "Conn1" }
        };

        var sender = Substitute.For<ServiceBusSender>();
        _publisherPool.GetAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(sender);

        await _bus.PublishMessageAsync("OrderCreated", new byte[] { 1, 2, 3 });

        await _publisherPool.Received(1).GetAsync("Orders", "Conn1");
        await sender.Received(1).SendMessageAsync(Arg.Is<ServiceBusMessage>(m => m.Subject == "OrderCreated"));
    }

    [Fact]
    public async Task ProcessEvent_DeduplicatesMessagesPerTopicInInbox()
    {
        var inbox = UseInbox();
        _distributedEventBusOptions.Handlers.Add<OrderCreatedHandler>();
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "Orders" },
            new() { TopicName = "Orders", ConnectionName = "Conn2" },
            new() { TopicName = "Orders/West" }
        };
        var callbacks = CaptureCallbacks();

        _bus.Initialize();

        var eventName = EventNameAttribute.GetNameOrDefault(typeof(OrderCreatedEto));
        await callbacks[("DefaultTopic", "DefaultSubscriber", "Default")](CreateReceivedMessage("42", eventName));
        await callbacks[("DefaultTopic", "DefaultSubscriber", "Default")](CreateReceivedMessage("42", eventName));
        await callbacks[("Orders", "DefaultSubscriber", "Default")](CreateReceivedMessage("42", eventName));
        await callbacks[("Orders", "DefaultSubscriber", "Default")](CreateReceivedMessage("42", eventName));
        await callbacks[("Orders", "DefaultSubscriber", "Conn2")](CreateReceivedMessage("42", eventName));
        await callbacks[("Orders", "DefaultSubscriber", "Default")](CreateReceivedMessage("West/456", eventName));
        await callbacks[("Orders/West", "DefaultSubscriber", "Default")](CreateReceivedMessage("456", eventName));
        await callbacks[("Orders", "DefaultSubscriber", "Default")](CreateReceivedMessage(null, eventName));

        var messageIds = inbox.Events.Select(e => e.MessageId).ToList();
        messageIds.Count.ShouldBe(6);
        messageIds.Count(id => id == "42").ShouldBe(1);
        messageIds.Count(id => id == null).ShouldBe(1);

        var additionalTopicMessageIds = messageIds.Where(id => id != null && id != "42").ToList();
        additionalTopicMessageIds.Count.ShouldBe(4);
        additionalTopicMessageIds.Distinct().Count().ShouldBe(4);
        additionalTopicMessageIds.ShouldAllBe(id => id.Length > 128 && id.Length <= 255);
    }

    [Fact]
    public async Task ProcessEvent_WithoutInbox_DoesNotCreateInboxMessageIds()
    {
        _distributedEventBusOptions.Handlers.Add<OrderCreatedHandler>();
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "Orders" }
        };
        var callbacks = CaptureCallbacks();

        _bus.Initialize();

        await callbacks[("Orders", "DefaultSubscriber", "Default")](CreateReceivedMessage("42", EventNameAttribute.GetNameOrDefault(typeof(OrderCreatedEto))));

        _bus.InboxMessageIds.ShouldBe(new[] { "42" });
    }

    [Fact]
    public async Task PublishAsync_UsesTheTopicsNormalizedForSubscribing()
    {
        _bus.TrimTopicNames = true;
        _options.EventTopicMap["OrderCreated"] = "Orders";
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = " Orders ", ConnectionName = "Conn2" }
        };
        var sender = Substitute.For<ServiceBusSender>();
        _publisherPool.GetAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(sender);

        _bus.Initialize();
        await _bus.PublishMessageAsync("OrderCreated", new byte[] { 1 });

        _consumerFactory.Received(1).CreateMessageConsumer("Orders", "DefaultSubscriber", "Conn2");
        await _publisherPool.Received(1).GetAsync("Orders", "Conn2");
    }

    [Fact]
    public async Task PublishAsync_NormalizesTheMappedTopicName()
    {
        _bus.TrimTopicNames = true;
        _options.EventTopicMap["OrderCreated"] = " Orders ";
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = " Orders ", ConnectionName = "Conn2" }
        };
        var sender = Substitute.For<ServiceBusSender>();
        _publisherPool.GetAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(sender);

        _bus.Initialize();
        await _bus.PublishMessageAsync("OrderCreated", new byte[] { 1 });

        await _publisherPool.Received(1).GetAsync("Orders", "Conn2");
    }

    [Fact]
    public void ValidateEventTopicMap_WithNormalizedTopicMappedToAnotherConnection_Throws()
    {
        _bus.TrimTopicNames = true;
        _options.EventTopicMap["OrderCreated"] = "DefaultTopic";
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = " DefaultTopic ", ConnectionName = "Conn2" }
        };

        Should.Throw<AbpException>(() => _bus.ValidateEventTopicMap());
        _consumerFactory.DidNotReceive().CreateMessageConsumer(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task PublishAsync_MatchesTopicNamesCaseInsensitively()
    {
        _options.EventTopicMap["OrderCreated"] = "orders";
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "Orders", ConnectionName = "Conn2" }
        };
        var sender = Substitute.For<ServiceBusSender>();
        _publisherPool.GetAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(sender);

        _bus.Initialize();
        await _bus.PublishMessageAsync("OrderCreated", new byte[] { 1 });

        await _publisherPool.Received(1).GetAsync("Orders", "Conn2");
    }

    [Fact]
    public void Initialize_WithDefaultTopicInDifferentCase_DoesNotCreateDuplicateConsumer()
    {
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "defaulttopic" }
        };

        _bus.Initialize();

        _consumerFactory.Received(1).CreateMessageConsumer(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task SetupSubscriptionsAsync_PreparesTheProcessorsOfAllTopics()
    {
        _options.ConnectionName = null;
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "Orders", ConnectionName = "Conn2" }
        };
        var processorPool = Substitute.For<IProcessorPool>();
        _serviceScopeFactory.CreateScope().ServiceProvider.GetService(typeof(IProcessorPool)).Returns(processorPool);

        await _bus.SetupSubscriptionsAsync();

        // The same connection name as the consumers use, so the consumers get the prepared processors.
        await processorPool.Received(1).GetAsync("DefaultSubscriber", "DefaultTopic", "Default");
        await processorPool.Received(1).GetAsync("DefaultSubscriber", "Orders", "Conn2");
    }

    [Fact]
    public async Task InitializeAsync_SetsUpSubscriptionsAfterSubscribingHandlersAndBeforeConsuming()
    {
        _distributedEventBusOptions.Handlers.Add<OrderCreatedHandler>();
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "Orders" }
        };

        var calls = new List<string>();
        _bus.OnSetupSubscriptions = () => calls.Add($"Setup handlers={_bus.GetHandlerFactoryCount(typeof(OrderCreatedEto))}");
        _consumerFactory.CreateMessageConsumer(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(callInfo =>
            {
                var topicName = callInfo.ArgAt<string>(0);
                var consumer = Substitute.For<IAzureServiceBusMessageConsumer>();
                consumer
                    .When(x => x.OnMessageReceived(Arg.Any<Func<ServiceBusReceivedMessage, Task>>()))
                    .Do(_ => calls.Add("Consume " + topicName));
                return consumer;
            });

        await _bus.InitializeAsync();

        calls.ShouldBe(new[] { "Setup handlers=1", "Consume DefaultTopic", "Consume Orders" });
    }

    [Fact]
    public void Initialize_LeavesCreatingTheSubscriptionsToTheConsumers()
    {
        _distributedEventBusOptions.Handlers.Add<OrderCreatedHandler>();
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "Orders" }
        };

        var calls = new List<string>();
        _bus.OnSetupSubscriptions = () => calls.Add("Setup");
        _consumerFactory.CreateMessageConsumer(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(callInfo =>
            {
                var topicName = callInfo.ArgAt<string>(0);
                var consumer = Substitute.For<IAzureServiceBusMessageConsumer>();
                consumer
                    .When(x => x.OnMessageReceived(Arg.Any<Func<ServiceBusReceivedMessage, Task>>()))
                    .Do(_ => calls.Add($"Consume {topicName} handlers={_bus.GetHandlerFactoryCount(typeof(OrderCreatedEto))}"));
                return consumer;
            });

        _bus.Initialize();

        calls.ShouldBe(new[] { "Consume DefaultTopic handlers=1", "Consume Orders handlers=1" });
    }

    [Fact]
    public async Task InitializeAsync_WithoutTopics_DoesNotSetUpSubscriptions()
    {
        var setups = 0;
        _bus.OnSetupSubscriptions = () => setups++;

        await _bus.InitializeAsync();

        setups.ShouldBe(0);
    }

    [Fact]
    public async Task PublishManyFromOutboxAsync_DoesNotPublishAnyTopicWhenAnEventDoesNotFitInItsBatch()
    {
        _options.EventTopicMap["OrderCreated"] = "Orders";

        var ordersSender = CreateSender(ServiceBusModelFactory.ServiceBusMessageBatch(256 * 1024, new List<ServiceBusMessage>()));
        _publisherPool.GetAsync("Orders", "Default").Returns(ordersSender);

        var defaultSender = CreateSender(ServiceBusModelFactory.ServiceBusMessageBatch(
            256 * 1024,
            new List<ServiceBusMessage>(),
            tryAddCallback: _ => false));
        _publisherPool.GetAsync("DefaultTopic", "Default").Returns(defaultSender);

        var events = new[]
        {
            new OutgoingEventInfo(Guid.NewGuid(), "OrderCreated", new byte[] { 1 }, DateTime.UtcNow),
            new OutgoingEventInfo(Guid.NewGuid(), "SomethingElse", new byte[] { 2 }, DateTime.UtcNow)
        };

        await Should.ThrowAsync<AbpException>(() => _bus.PublishManyFromOutboxAsync(events, new OutboxConfig("Test")));

        await ordersSender.DidNotReceive().SendMessagesAsync(Arg.Any<ServiceBusMessageBatch>());
        await defaultSender.DidNotReceive().SendMessagesAsync(Arg.Any<ServiceBusMessageBatch>());
        await _localEventBus.DidNotReceive().PublishAsync(Arg.Any<DistributedEventSent>(), Arg.Any<bool>());
    }

    [Fact]
    public void ValidateEventTopicMap_WithEmptyMappedTopic_Throws()
    {
        _options.EventTopicMap["OrderCreated"] = " ";

        Should.Throw<AbpException>(() => _bus.ValidateEventTopicMap());
    }

    [Fact]
    public async Task PublishManyFromOutboxAsync_TriggersSentEventsOfPublishedTopicsWhenAnotherTopicFails()
    {
        _options.EventTopicMap["OrderCreated"] = "Orders";

        var ordersMessages = new List<ServiceBusMessage>();
        var ordersSender = Substitute.For<ServiceBusSender>();
        ordersSender.CreateMessageBatchAsync()
            .Returns(_ => ServiceBusModelFactory.ServiceBusMessageBatch(256 * 1024, ordersMessages));
        _publisherPool.GetAsync("Orders", "Default").Returns(ordersSender);

        var defaultSender = CreateSender(ServiceBusModelFactory.ServiceBusMessageBatch(256 * 1024, new List<ServiceBusMessage>()));
        defaultSender.SendMessagesAsync(Arg.Any<ServiceBusMessageBatch>())
            .Returns(Task.FromException(new ServiceBusException("Publish failed", ServiceBusFailureReason.ServiceBusy)));
        _publisherPool.GetAsync("DefaultTopic", "Default").Returns(defaultSender);

        var events = new[]
        {
            new OutgoingEventInfo(Guid.NewGuid(), "OrderCreated", new byte[] { 1 }, DateTime.UtcNow),
            new OutgoingEventInfo(Guid.NewGuid(), "SomethingElse", new byte[] { 2 }, DateTime.UtcNow)
        };

        var exception = await Should.ThrowAsync<ServiceBusException>(() => _bus.PublishManyFromOutboxAsync(events, new OutboxConfig("Test")));
        exception.Reason.ShouldBe(ServiceBusFailureReason.ServiceBusy);

        await _localEventBus.Received(1).PublishAsync(Arg.Is<DistributedEventSent>(e => e.EventName == "OrderCreated"), false);
        await _localEventBus.DidNotReceive().PublishAsync(Arg.Is<DistributedEventSent>(e => e.EventName == "SomethingElse"), false);

        // The outbox retries the whole batch, and the already published events keep their message ids.
        await Should.ThrowAsync<ServiceBusException>(() => _bus.PublishManyFromOutboxAsync(events, new OutboxConfig("Test")));

        ordersMessages.Count.ShouldBe(2);
        ordersMessages[1].MessageId.ShouldBe(ordersMessages[0].MessageId);
    }

    [Fact]
    public async Task PublishManyFromOutboxAsync_WithoutConnectionName_PassesNullConnectionNameAsBefore()
    {
        _options.ConnectionName = null;
        var sender = CreateSender(ServiceBusModelFactory.ServiceBusMessageBatch(256 * 1024, new List<ServiceBusMessage>()));
        _publisherPool.GetAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(sender);

        await _bus.PublishManyFromOutboxAsync(
            new[] { new OutgoingEventInfo(Guid.NewGuid(), "SomethingElse", new byte[] { 1 }, DateTime.UtcNow) },
            new OutboxConfig("Test"));

        await _publisherPool.Received(1).GetAsync("DefaultTopic", null);
    }

    [Fact]
    public void ValidateEventTopicMap_WithDefaultTopicMappedToAnotherConnection_Throws()
    {
        _options.EventTopicMap["OrderCreated"] = "DefaultTopic";
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "DefaultTopic", ConnectionName = "Conn2" }
        };

        Should.Throw<AbpException>(() => _bus.ValidateEventTopicMap());
        _consumerFactory.DidNotReceive().CreateMessageConsumer(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task PublishAsync_WithTopicMappedToMultipleConnections_Throws()
    {
        _options.EventTopicMap["OrderCreated"] = "Orders";
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "Orders", ConnectionName = "Conn1" },
            new() { TopicName = "Orders", ConnectionName = "Conn2" }
        };

        await Should.ThrowAsync<AbpException>(() => _bus.PublishMessageAsync("OrderCreated", new byte[] { 1 }));
    }

    [Fact]
    public async Task PublishAsync_WithUnmappedEvent_PublishesToDefaultTopic()
    {
        _options.EventTopicMap["OrderCreated"] = "Orders";

        var sender = Substitute.For<ServiceBusSender>();
        _publisherPool.GetAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(sender);

        await _bus.PublishMessageAsync("SomethingElse", new byte[] { 1, 2, 3 });

        await _publisherPool.Received(1).GetAsync("DefaultTopic", "Default");
    }

    [Fact]
    public async Task PublishManyFromOutboxAsync_GroupsEventsByTopic()
    {
        _options.EventTopicMap["OrderCreated"] = "Orders";
        _options.Topics = new List<AzureEventBusTopicOptions>
        {
            new() { TopicName = "Orders", SubscriberName = "OrdersSub", ConnectionName = "Conn1" }
        };

        var ordersMessages = new List<ServiceBusMessage>();
        var ordersBatch = ServiceBusModelFactory.ServiceBusMessageBatch(256 * 1024, ordersMessages);
        var ordersSender = CreateSender(ordersBatch);
        _publisherPool.GetAsync("Orders", "Conn1").Returns(ordersSender);

        var defaultMessages = new List<ServiceBusMessage>();
        var defaultBatch = ServiceBusModelFactory.ServiceBusMessageBatch(256 * 1024, defaultMessages);
        var defaultSender = CreateSender(defaultBatch);
        _publisherPool.GetAsync("DefaultTopic", "Default").Returns(defaultSender);

        var events = new[]
        {
            new OutgoingEventInfo(Guid.NewGuid(), "OrderCreated", new byte[] { 1 }, DateTime.UtcNow),
            new OutgoingEventInfo(Guid.NewGuid(), "OrderCreated", new byte[] { 2 }, DateTime.UtcNow),
            new OutgoingEventInfo(Guid.NewGuid(), "SomethingElse", new byte[] { 3 }, DateTime.UtcNow)
        };

        await _bus.PublishManyFromOutboxAsync(events, new OutboxConfig("Test"));

        await ordersSender.Received(1).SendMessagesAsync(Arg.Any<ServiceBusMessageBatch>());
        await ordersSender.Received(1).SendMessagesAsync(ordersBatch);
        await defaultSender.Received(1).SendMessagesAsync(Arg.Any<ServiceBusMessageBatch>());
        await defaultSender.Received(1).SendMessagesAsync(defaultBatch);
        ordersMessages.Select(m => m.Subject).ShouldBe(new[] { "OrderCreated", "OrderCreated" });
        defaultMessages.Select(m => m.Subject).ShouldBe(new[] { "SomethingElse" });
    }

    private FakeEventInbox UseInbox()
    {
        var inbox = new FakeEventInbox();
        _distributedEventBusOptions.Inboxes.Configure(config => config.ImplementationType = typeof(FakeEventInbox));
        _serviceScopeFactory.CreateScope().ServiceProvider.GetService(typeof(FakeEventInbox)).Returns(inbox);
        return inbox;
    }

    private Dictionary<(string TopicName, string SubscriberName, string ConnectionName), Func<ServiceBusReceivedMessage, Task>> CaptureCallbacks()
    {
        var callbacks = new Dictionary<(string TopicName, string SubscriberName, string ConnectionName), Func<ServiceBusReceivedMessage, Task>>();
        _consumerFactory.CreateMessageConsumer(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(callInfo =>
            {
                var key = (callInfo.ArgAt<string>(0), callInfo.ArgAt<string>(1), callInfo.ArgAt<string>(2) ?? "Default");
                var consumer = Substitute.For<IAzureServiceBusMessageConsumer>();
                consumer
                    .When(x => x.OnMessageReceived(Arg.Any<Func<ServiceBusReceivedMessage, Task>>()))
                    .Do(x => callbacks[key] = x.Arg<Func<ServiceBusReceivedMessage, Task>>());
                return consumer;
            });
        return callbacks;
    }

    private static ServiceBusReceivedMessage CreateReceivedMessage(string messageId, string eventName)
    {
        return ServiceBusModelFactory.ServiceBusReceivedMessage(
            body: BinaryData.FromBytes(new byte[] { 1 }),
            messageId: messageId,
            subject: eventName);
    }

    private static ServiceBusSender CreateSender(ServiceBusMessageBatch batch)
    {
        var sender = Substitute.For<ServiceBusSender>();
        sender.CreateMessageBatchAsync().Returns(batch);
        return sender;
    }

    public class FakeEventInbox : IEventInbox
    {
        public List<IncomingEventInfo> Events { get; } = new();

        public Task EnqueueAsync(IncomingEventInfo incomingEvent)
        {
            Events.Add(incomingEvent);
            return Task.CompletedTask;
        }

        public Task<bool> ExistsByMessageIdAsync(string messageId)
        {
            return Task.FromResult(Events.Any(e => e.MessageId == messageId));
        }

        public Task<List<IncomingEventInfo>> GetWaitingEventsAsync(int maxCount, Expression<Func<IIncomingEventInfo, bool>> filter = null, CancellationToken cancellationToken = default)
        {
            throw new NotImplementedException();
        }

        public Task MarkAsProcessedAsync(Guid id)
        {
            throw new NotImplementedException();
        }

        public Task RetryLaterAsync(Guid id, int retryCount, DateTime? nextRetryTime)
        {
            throw new NotImplementedException();
        }

        public Task MarkAsDiscardAsync(Guid id)
        {
            throw new NotImplementedException();
        }

        public Task DeleteOldEventsAsync()
        {
            throw new NotImplementedException();
        }
    }

    public class OrderCreatedEto
    {
    }

    public class OrderCreatedHandler : IDistributedEventHandler<OrderCreatedEto>
    {
        public Task HandleEventAsync(OrderCreatedEto eventData)
        {
            return Task.CompletedTask;
        }
    }

    private class TestableAzureDistributedEventBus : AzureDistributedEventBus
    {
        public TestableAzureDistributedEventBus(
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
            : base(serviceScopeFactory, currentTenant, unitOfWorkManager, abpDistributedEventBusOptions,
                guidGenerator, clock, abpAzureEventBusOptions, serializer, messageConsumerFactory,
                publisherPool, eventHandlerInvoker, localEventBus, correlationIdProvider)
        {
        }

        public Task PublishMessageAsync(string eventName, byte[] body)
        {
            return PublishAsync(eventName, body, null, null);
        }

        public List<string> InboxMessageIds { get; } = new();

        public bool TrimTopicNames { get; set; }

        public List<bool> ConsumerAssignedOnSubscribe { get; } = new();

        public Action OnSetupSubscriptions { get; set; }

        public override Task SetupSubscriptionsAsync()
        {
            if (OnSetupSubscriptions == null)
            {
                return base.SetupSubscriptionsAsync();
            }

            OnSetupSubscriptions();
            return Task.CompletedTask;
        }

        public override IDisposable Subscribe(Type eventType, IEventHandlerFactory factory)
        {
            ConsumerAssignedOnSubscribe.Add(Consumer != null);
            return base.Subscribe(eventType, factory);
        }

        protected override AzureEventBusTopicOptions NormalizeTopicOptions(AzureEventBusTopicOptions topicOptions)
        {
            var normalized = base.NormalizeTopicOptions(topicOptions);
            if (TrimTopicNames)
            {
                normalized.TopicName = normalized.TopicName.Trim();
            }

            return normalized;
        }

        protected override Task<bool> AddToInboxAsync(
            string messageId,
            string eventName,
            Type eventType,
            object eventData,
            string correlationId,
            Guid? tenantId = null)
        {
            InboxMessageIds.Add(messageId);

            // Without an inbox, return true to skip the handlers, which can't be resolved in these tests.
            return AbpDistributedEventBusOptions.Inboxes.Count > 0
                ? base.AddToInboxAsync(messageId, eventName, eventType, eventData, correlationId, tenantId)
                : Task.FromResult(true);
        }

        public int GetHandlerFactoryCount(Type eventType)
        {
            return HandlerFactories.TryGetValue(eventType, out var factories) ? factories.Count : 0;
        }
    }
}
