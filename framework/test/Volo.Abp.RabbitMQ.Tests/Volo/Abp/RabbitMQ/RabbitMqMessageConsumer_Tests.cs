#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using RabbitMQ.Client;
using Shouldly;
using Volo.Abp.ExceptionHandling;
using Volo.Abp.Threading;
using Xunit;

namespace Volo.Abp.RabbitMQ;

public class RabbitMqMessageConsumer_Tests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task Should_Not_Start_Consuming_Until_A_Callback_Is_Registered()
    {
        var fixture = new ConsumerFixture();
        using var consumer = fixture.CreateConsumer();

        consumer.Initialize(CreateExchange(), CreateQueue());

        (await fixture.QosConfigured.Task.WaitAsync(Timeout)).ShouldBeTrue();
        await Task.Delay(200);

        consumer.OnMessageReceived((_, _) => Task.CompletedTask);

        (await fixture.ConsumeStarted.Task.WaitAsync(Timeout)).ShouldBeTrue();
        fixture.ConsumeStartedBeforeCallback.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Start_Consuming_When_A_Callback_Is_Registered_Before_Initialize()
    {
        var fixture = new ConsumerFixture();
        using var consumer = fixture.CreateConsumer();

        consumer.OnMessageReceived((_, _) => Task.CompletedTask);
        consumer.Initialize(CreateExchange(), CreateQueue());

        (await fixture.ConsumeStarted.Task.WaitAsync(Timeout)).ShouldBeTrue();
        fixture.ConsumeStartedBeforeCallback.ShouldBeFalse();
    }

    [Fact]
    public async Task Dispose_Should_Not_Hang_While_Waiting_For_A_Callback()
    {
        var fixture = new ConsumerFixture();
        var consumer = fixture.CreateConsumer();

        consumer.Initialize(CreateExchange(), CreateQueue());

        (await fixture.QosConfigured.Task.WaitAsync(Timeout)).ShouldBeTrue();

        var dispose = Task.Run(consumer.Dispose);
        (await Task.WhenAny(dispose, Task.Delay(Timeout))).ShouldBe(dispose);
        await dispose;

        fixture.ConsumeStarted.Task.IsCompleted.ShouldBeFalse();
    }

    private static ExchangeDeclareConfiguration CreateExchange()
    {
        return new ExchangeDeclareConfiguration("TestExchange", ExchangeType.Direct);
    }

    private static QueueDeclareConfiguration CreateQueue()
    {
        // The consumer configures the prefetch count right before it waits for a callback.
        return new QueueDeclareConfiguration("TestQueue", prefetchCount: 1);
    }

    private sealed class ConsumerFixture
    {
        public IChannel Channel { get; }

        public TaskCompletionSource<bool> QosConfigured { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<bool> ConsumeStarted { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        public volatile bool ConsumeStartedBeforeCallback;

        public ConsumerFixture()
        {
            Channel = Substitute.For<IChannel>();
            Channel.IsOpen.Returns(true);
            Channel.IsClosed.Returns(false);

            Channel
                .BasicQosAsync(Arg.Any<uint>(), Arg.Any<ushort>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
                .Returns(_ =>
                {
                    QosConfigured.TrySetResult(true);
                    return Task.CompletedTask;
                });

            Channel
                .BasicConsumeAsync(
                    Arg.Any<string>(),
                    Arg.Any<bool>(),
                    Arg.Any<string>(),
                    Arg.Any<bool>(),
                    Arg.Any<bool>(),
                    Arg.Any<IDictionary<string, object?>?>(),
                    Arg.Any<IAsyncBasicConsumer>(),
                    Arg.Any<CancellationToken>())
                .Returns(_ =>
                {
                    if (_consumer?.HasCallbacks != true)
                    {
                        ConsumeStartedBeforeCallback = true;
                    }

                    ConsumeStarted.TrySetResult(true);
                    return Task.FromResult("consumer-tag");
                });
        }

        private TestRabbitMqMessageConsumer? _consumer;

        public RabbitMqMessageConsumer CreateConsumer()
        {
            var connection = Substitute.For<IConnection>();
            connection
                .CreateChannelAsync(Arg.Any<CreateChannelOptions?>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult(Channel));

            var connectionPool = Substitute.For<IConnectionPool>();
            connectionPool.GetAsync(Arg.Any<string?>()).Returns(Task.FromResult(connection));

            _consumer = new TestRabbitMqMessageConsumer(connectionPool);
            return _consumer;
        }
    }

    private sealed class TestRabbitMqMessageConsumer : RabbitMqMessageConsumer
    {
        public bool HasCallbacks => !Callbacks.IsEmpty;

        public TestRabbitMqMessageConsumer(IConnectionPool connectionPool)
            : base(connectionPool, new AbpAsyncTimer(), NullExceptionNotifier.Instance)
        {
        }
    }
}
