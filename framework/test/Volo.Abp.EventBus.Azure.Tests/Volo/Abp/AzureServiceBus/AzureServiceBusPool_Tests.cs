using System.Threading.Tasks;
using Azure;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using NSubstitute;
using Shouldly;
using Xunit;

namespace Volo.Abp.AzureServiceBus;

public class AzureServiceBusPool_Tests
{
    private readonly IConnectionPool _connectionPool;

    public AzureServiceBusPool_Tests()
    {
        _connectionPool = Substitute.For<IConnectionPool>();
        _connectionPool.GetAdministrationClient(Arg.Any<string>()).Returns(_ => CreateAdministrationClient());
        _connectionPool.GetClient(Arg.Any<string>()).Returns(_ => CreateClient());
    }

    [Fact]
    public async Task PublisherPool_Should_Not_Share_Senders_Between_Connections()
    {
        var pool = new PublisherPool(_connectionPool);

        var first = await pool.GetAsync("Orders", "Conn1");
        var second = await pool.GetAsync("Orders", "Conn2");

        first.ShouldNotBeSameAs(second);
        _connectionPool.Received(1).GetClient("Conn1");
        _connectionPool.Received(1).GetClient("Conn2");
    }

    [Fact]
    public async Task PublisherPool_Should_Treat_Null_Connection_As_Default()
    {
        var pool = new PublisherPool(_connectionPool);

        var first = await pool.GetAsync("Orders", null);
        var second = await pool.GetAsync("Orders", AzureServiceBusConnections.DefaultConnectionName);

        first.ShouldBeSameAs(second);
        _connectionPool.Received(1).GetClient(null);
    }

    [Fact]
    public async Task ProcessorPool_Should_Not_Share_Processors_Between_Connections()
    {
        var pool = new ProcessorPool(Microsoft.Extensions.Options.Options.Create(new AbpAzureServiceBusOptions()), _connectionPool);

        var first = await pool.GetAsync("Sub", "Orders", "Conn1");
        var second = await pool.GetAsync("Sub", "Orders", "Conn2");

        first.ShouldNotBeSameAs(second);
        _connectionPool.Received(1).GetClient("Conn1");
        _connectionPool.Received(1).GetClient("Conn2");
    }

    [Fact]
    public async Task ProcessorPool_Should_Not_Check_The_Subscription_Of_A_Pooled_Processor_Again()
    {
        var pool = new ProcessorPool(Microsoft.Extensions.Options.Options.Create(new AbpAzureServiceBusOptions()), _connectionPool);

        var first = await pool.GetAsync("Sub", "Orders", "Default");

        _connectionPool.ClearReceivedCalls();
        _connectionPool.GetAdministrationClient(Arg.Any<string>())
            .Returns<ServiceBusAdministrationClient>(_ => throw new ServiceBusException("busy", ServiceBusFailureReason.ServiceBusy));

        var second = await pool.GetAsync("Sub", "Orders", "Default");

        second.ShouldBeSameAs(first);
        _connectionPool.DidNotReceive().GetAdministrationClient(Arg.Any<string>());
    }

    [Fact]
    public async Task ProcessorPool_Should_Not_Mix_Topic_And_Subscription_Names()
    {
        var pool = new ProcessorPool(Microsoft.Extensions.Options.Options.Create(new AbpAzureServiceBusOptions()), _connectionPool);

        var first = await pool.GetAsync("east-sub", "orders", "Default");
        var second = await pool.GetAsync("sub", "orders-east", "Default");

        first.ShouldNotBeSameAs(second);
    }

    [Fact]
    public async Task SetupSubscriptionAsync_Should_Ignore_Entities_Created_By_Others()
    {
        var client = Substitute.For<ServiceBusAdministrationClient>();
        client.TopicExistsAsync(Arg.Any<string>())
            .Returns(Response.FromValue(false, Substitute.For<Response>()), Response.FromValue(true, Substitute.For<Response>()));
        client.SubscriptionExistsAsync(Arg.Any<string>(), Arg.Any<string>())
            .Returns(Response.FromValue(false, Substitute.For<Response>()), Response.FromValue(true, Substitute.For<Response>()));
        client.CreateTopicAsync(Arg.Any<string>())
            .Returns<Task<Response<TopicProperties>>>(_ => throw new ServiceBusException("exists", ServiceBusFailureReason.MessagingEntityAlreadyExists));
        client.CreateSubscriptionAsync(Arg.Any<string>(), Arg.Any<string>())
            .Returns<Task<Response<SubscriptionProperties>>>(_ => throw new ServiceBusException("exists", ServiceBusFailureReason.MessagingEntityAlreadyExists));

        await client.SetupSubscriptionAsync("Orders", "Sub");

        await client.Received(1).CreateSubscriptionAsync("Orders", "Sub");
    }

    [Fact]
    public async Task SetupTopicAsync_Should_Throw_When_The_Name_Is_Used_By_Another_Entity()
    {
        var client = Substitute.For<ServiceBusAdministrationClient>();
        client.TopicExistsAsync(Arg.Any<string>())
            .Returns(Response.FromValue(false, Substitute.For<Response>()));
        client.CreateTopicAsync(Arg.Any<string>())
            .Returns<Task<Response<TopicProperties>>>(_ => throw new ServiceBusException("exists", ServiceBusFailureReason.MessagingEntityAlreadyExists));

        await Should.ThrowAsync<ServiceBusException>(() => client.SetupTopicAsync("Orders"));
    }

    [Fact]
    public async Task SetupTopicAsync_Should_Not_Ignore_Other_Errors()
    {
        var client = Substitute.For<ServiceBusAdministrationClient>();
        client.TopicExistsAsync(Arg.Any<string>())
            .Returns(Response.FromValue(false, Substitute.For<Response>()));
        client.CreateTopicAsync(Arg.Any<string>())
            .Returns<Task<Response<TopicProperties>>>(_ => throw new ServiceBusException("busy", ServiceBusFailureReason.ServiceBusy));

        await Should.ThrowAsync<ServiceBusException>(() => client.SetupTopicAsync("Orders"));
    }

    private static ServiceBusAdministrationClient CreateAdministrationClient()
    {
        var client = Substitute.For<ServiceBusAdministrationClient>();
        client.TopicExistsAsync(Arg.Any<string>())
            .Returns(Response.FromValue(true, Substitute.For<Response>()));
        client.SubscriptionExistsAsync(Arg.Any<string>(), Arg.Any<string>())
            .Returns(Response.FromValue(true, Substitute.For<Response>()));
        return client;
    }

    private static ServiceBusClient CreateClient()
    {
        var client = Substitute.For<ServiceBusClient>();
        client.CreateSender(Arg.Any<string>()).Returns(_ => Substitute.For<ServiceBusSender>());
        client.CreateProcessor(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ServiceBusProcessorOptions>())
            .Returns(_ => Substitute.For<ServiceBusProcessor>());
        return client;
    }
}
