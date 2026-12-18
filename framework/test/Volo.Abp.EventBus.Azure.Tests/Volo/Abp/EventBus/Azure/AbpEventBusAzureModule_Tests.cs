using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Volo.Abp.AzureServiceBus;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.EventBus.Local;
using Volo.Abp.Guids;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Timing;
using Volo.Abp.Tracing;
using Volo.Abp.Uow;
using Xunit;

namespace Volo.Abp.EventBus.Azure;

public class AbpEventBusAzureModule_Tests
{
    [Fact]
    public async Task Should_Validate_And_Create_The_Subscriptions_Before_Consuming()
    {
        var calls = new List<string>();
        var consumerFactory = Substitute.For<IAzureServiceBusMessageConsumerFactory>();
        consumerFactory.CreateMessageConsumer(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(_ =>
            {
                var consumer = Substitute.For<IAzureServiceBusMessageConsumer>();
                consumer
                    .When(x => x.OnMessageReceived(Arg.Any<Func<ServiceBusReceivedMessage, Task>>()))
                    .Do(__ => calls.Add("Consume"));
                return consumer;
            });
        var eventBus = CreateEventBus(consumerFactory, options => options.Topics.Add(new AzureEventBusTopicOptions { TopicName = "Orders" }));
        eventBus.When(x => x.ValidateEventTopicMap()).Do(_ => calls.Add("Validate"));
        eventBus.When(x => x.SetupSubscriptionsAsync()).Do(_ => calls.Add("Setup"));

        var services = CreateServices(options =>
        {
            options.IsServiceBusDisabled = false;
            options.Topics.Add(new AzureEventBusTopicOptions { TopicName = "Orders" });
            options.EventTopicMap["OrderCreated"] = "Orders";
        });
        services.AddSingleton(eventBus);

        await InitializeAsync(services);

        calls.ShouldBe(new[] { "Validate", "Setup", "Consume", "Consume" });
    }

    [Fact]
    public void Should_Initialize_Without_Waiting_For_The_Subscriptions_In_The_Synchronous_Initialization()
    {
        var calls = new List<string>();
        var consumerFactory = Substitute.For<IAzureServiceBusMessageConsumerFactory>();
        consumerFactory.CreateMessageConsumer(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(_ =>
            {
                var consumer = Substitute.For<IAzureServiceBusMessageConsumer>();
                consumer
                    .When(x => x.OnMessageReceived(Arg.Any<Func<ServiceBusReceivedMessage, Task>>()))
                    .Do(__ => calls.Add("Consume"));
                return consumer;
            });
        var eventBus = CreateEventBus(consumerFactory, options => options.Topics.Add(new AzureEventBusTopicOptions { TopicName = "Orders" }));
        eventBus.When(x => x.ValidateEventTopicMap()).Do(_ => calls.Add("Validate"));
        eventBus.When(x => x.SetupSubscriptionsAsync()).Do(_ => calls.Add("Setup"));

        var services = CreateServices(options =>
        {
            options.IsServiceBusDisabled = false;
            options.Topics.Add(new AzureEventBusTopicOptions { TopicName = "Orders" });
            options.EventTopicMap["OrderCreated"] = "Orders";
        });
        services.AddSingleton(eventBus);

        using (var serviceProvider = services.BuildServiceProvider())
        {
            new AbpEventBusAzureModule().OnApplicationInitialization(new ApplicationInitializationContext(serviceProvider));
        }

        calls.ShouldBe(new[] { "Validate", "Consume", "Consume" });
    }

    [Fact]
    public async Task Should_Not_Create_The_Subscriptions_Without_Topics()
    {
        var eventBus = CreateEventBus();
        var services = CreateServices(options => options.IsServiceBusDisabled = false);
        services.AddSingleton(eventBus);

        await InitializeAsync(services);

        await eventBus.DidNotReceive().SetupSubscriptionsAsync();
        eventBus.DidNotReceive().ValidateEventTopicMap();
    }

    [Fact]
    public async Task Should_Not_Create_The_Subscriptions_For_A_Wrong_Mapping()
    {
        var eventBus = CreateEventBus();
        eventBus.When(x => x.ValidateEventTopicMap()).Throw(new AbpException("Wrong mapping"));
        var services = CreateServices(options =>
        {
            options.IsServiceBusDisabled = false;
            options.Topics.Add(new AzureEventBusTopicOptions { TopicName = "Orders" });
            options.EventTopicMap["OrderCreated"] = "Orders";
        });
        services.AddSingleton(eventBus);

        await Should.ThrowAsync<AbpException>(() => InitializeAsync(services));

        await eventBus.DidNotReceive().SetupSubscriptionsAsync();
    }

    private static AzureDistributedEventBus CreateEventBus(
        IAzureServiceBusMessageConsumerFactory consumerFactory = null,
        Action<AbpAzureEventBusOptions> configureOptions = null)
    {
        var options = new AbpAzureEventBusOptions { TopicName = "DefaultTopic", SubscriberName = "DefaultSubscriber" };
        configureOptions?.Invoke(options);

        var eventBus = Substitute.ForPartsOf<AzureDistributedEventBus>(
            Substitute.For<IServiceScopeFactory>(),
            Substitute.For<ICurrentTenant>(),
            Substitute.For<IUnitOfWorkManager>(),
            Microsoft.Extensions.Options.Options.Create(new AbpDistributedEventBusOptions()),
            Substitute.For<IGuidGenerator>(),
            Substitute.For<IClock>(),
            Microsoft.Extensions.Options.Options.Create(options),
            Substitute.For<IAzureServiceBusSerializer>(),
            consumerFactory ?? Substitute.For<IAzureServiceBusMessageConsumerFactory>(),
            Substitute.For<IPublisherPool>(),
            Substitute.For<IEventHandlerInvoker>(),
            Substitute.For<ILocalEventBus>(),
            Substitute.For<ICorrelationIdProvider>());
        eventBus.When(x => x.ValidateEventTopicMap()).DoNotCallBase();
        eventBus.When(x => x.SetupSubscriptionsAsync()).DoNotCallBase();
        eventBus.SetupSubscriptionsAsync().Returns(Task.CompletedTask);
        return eventBus;
    }

    private static IServiceCollection CreateServices(Action<AbpAzureEventBusOptions> configureOptions)
    {
        var services = new ServiceCollection();
        services.Configure<AbpAzureEventBusOptions>(options =>
        {
            options.TopicName = "DefaultTopic";
            options.SubscriberName = "DefaultSubscriber";
            options.IsServiceBusDisabled = true;
            options.Topics = new List<AzureEventBusTopicOptions>();
            configureOptions(options);
        });
        return services;
    }

    private static async Task InitializeAsync(IServiceCollection services)
    {
        await using (var serviceProvider = services.BuildServiceProvider())
        {
            await new AbpEventBusAzureModule().OnApplicationInitializationAsync(new ApplicationInitializationContext(serviceProvider));
        }
    }
}
