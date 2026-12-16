#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;
using Xunit;

namespace Volo.Abp.Kafka;

public class KafkaMessageConsumer_Tests
{
    [Fact]
    public async Task Should_Not_Subscribe_Until_A_Callback_Is_Registered()
    {
        using var consumerFake = new KafkaConsumerFake();
        var pool = Substitute.For<IConsumerPool>();
        pool.Get(Arg.Any<string>(), Arg.Any<string?>()).Returns(consumerFake.Consumer);

        using var messageConsumer = new TestKafkaMessageConsumer(pool);

        var subscribed = KafkaTestHelper.NewSignal();
        var subscribedWithCallback = false;
        consumerFake.Consumer
            .When(consumer => consumer.Subscribe(Arg.Any<string>()))
            .Do(_ =>
            {
                subscribedWithCallback = messageConsumer.HasCallbacks;
                subscribed.TrySetResult(true);
            });

        messageConsumer.Initialize("TestTopic", "TestGroup");

        await messageConsumer.FirstTickCompleted.Task.WaitAsync(KafkaTestHelper.Timeout);
        await Task.Delay(200);
        consumerFake.Consumer.DidNotReceive().Subscribe(Arg.Any<string>());

        messageConsumer.OnMessageReceived(_ => Task.CompletedTask);

        await subscribed.Task.WaitAsync(KafkaTestHelper.Timeout);
        subscribedWithCallback.ShouldBeTrue();
        consumerFake.Consumer.Received(1).Subscribe("TestTopic");
    }

    [Fact]
    public async Task Dispose_Should_Not_Hang_While_Waiting_For_A_Callback()
    {
        using var consumerFake = new KafkaConsumerFake();
        var pool = Substitute.For<IConsumerPool>();
        pool.Get(Arg.Any<string>(), Arg.Any<string?>()).Returns(consumerFake.Consumer);

        var messageConsumer = new TestKafkaMessageConsumer(pool);
        messageConsumer.Initialize("TestTopic", "TestGroup");

        await messageConsumer.FirstTickCompleted.Task.WaitAsync(KafkaTestHelper.Timeout);
        messageConsumer.HasConsumer.ShouldBeTrue();

        await Task.Run(messageConsumer.Dispose).WaitAsync(KafkaTestHelper.Timeout);

        // The Kafka consumer is released only after the consuming has stopped.
        messageConsumer.HasConsumer.ShouldBeFalse();
        consumerFake.Consumer.DidNotReceive().Subscribe(Arg.Any<string>());
    }

    [Fact]
    public async Task Should_Stop_Retrying_When_The_Pool_Is_Disposed()
    {
        var poolDisposedException = new ObjectDisposedException(nameof(ConsumerPool));
        var pool = Substitute.For<IConsumerPool>();
        pool.Get(Arg.Any<string>(), Arg.Any<string?>()).Returns(_ => throw poolDisposedException);

        var logger = new TestLogger<KafkaMessageConsumer>();
        using var messageConsumer = new TestKafkaMessageConsumer(pool)
        {
            Logger = logger
        };
        messageConsumer.OnMessageReceived(_ => Task.CompletedTask);
        messageConsumer.Initialize("TestTopic", "TestGroup");

        await messageConsumer.ThirdTickCompleted.Task.WaitAsync(KafkaTestHelper.Timeout);

        pool.Received(1).Get(Arg.Any<string>(), Arg.Any<string?>());

        var warning = logger.Entries.ShouldHaveSingleItem();
        warning.LogLevel.ShouldBe(LogLevel.Warning);
        warning.Exception.ShouldBeSameAs(poolDisposedException);
        warning.Message.ShouldContain("TestTopic");
    }
}
