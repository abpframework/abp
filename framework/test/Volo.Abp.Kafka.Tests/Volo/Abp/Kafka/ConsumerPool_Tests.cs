#nullable enable

using System;
using System.Threading.Tasks;
using Shouldly;
using Xunit;

namespace Volo.Abp.Kafka;

public class ConsumerPool_Tests
{
    [Fact]
    public async Task Should_Close_A_Consumer_Created_While_The_Pool_Is_Being_Disposed()
    {
        using var consumerFake = new KafkaConsumerFake();
        var creationStarted = KafkaTestHelper.NewSignal();
        var allowCreation = KafkaTestHelper.NewSignal();

        var pool = new TestConsumerPool();
        pool.SetConsumer(() =>
        {
            creationStarted.TrySetResult(true);
            allowCreation.Task.Wait(KafkaTestHelper.Timeout).ShouldBeTrue();
            return consumerFake.Consumer;
        });

        try
        {
            var get = Task.Run(() => pool.Get("TestGroup"));
            await creationStarted.Task.WaitAsync(KafkaTestHelper.Timeout);

            await Task.Run(pool.Dispose).WaitAsync(KafkaTestHelper.Timeout);
            allowCreation.SetResult(true);

            await Should.ThrowAsync<ObjectDisposedException>(get.WaitAsync(KafkaTestHelper.Timeout));
            consumerFake.ReleaseSteps.ShouldBe(new[] { "Unsubscribe", "Close", "Dispose" });
        }
        finally
        {
            allowCreation.TrySetResult(true);
        }
    }

    [Fact]
    public async Task Should_Close_A_Consumer_Returned_To_Two_Getters_While_Disposing_Once()
    {
        using var consumerFake = new KafkaConsumerFake();
        var firstCreationStarted = KafkaTestHelper.NewSignal();
        var secondCreationStarted = KafkaTestHelper.NewSignal();
        var allowCreation = KafkaTestHelper.NewSignal();

        // Both getters are past the disposed check of the Get method when the pool is disposed.
        var pool = new TestConsumerPool();
        pool.SetConsumer(() =>
        {
            firstCreationStarted.TrySetResult(true);
            allowCreation.Task.Wait(KafkaTestHelper.Timeout).ShouldBeTrue();
            return consumerFake.Consumer;
        }, "First");
        pool.SetConsumer(() =>
        {
            secondCreationStarted.TrySetResult(true);
            allowCreation.Task.Wait(KafkaTestHelper.Timeout).ShouldBeTrue();
            return consumerFake.Consumer;
        }, "Second");

        try
        {
            var firstGet = Task.Run(() => pool.Get("TestGroup", "First"));
            var secondGet = Task.Run(() => pool.Get("TestGroup", "Second"));
            await Task.WhenAll(firstCreationStarted.Task, secondCreationStarted.Task).WaitAsync(KafkaTestHelper.Timeout);

            await Task.Run(pool.Dispose).WaitAsync(KafkaTestHelper.Timeout);
            allowCreation.SetResult(true);

            await Should.ThrowAsync<ObjectDisposedException>(firstGet.WaitAsync(KafkaTestHelper.Timeout));
            await Should.ThrowAsync<ObjectDisposedException>(secondGet.WaitAsync(KafkaTestHelper.Timeout));
            consumerFake.ReleaseSteps.ShouldBe(new[] { "Unsubscribe", "Close", "Dispose" });
        }
        finally
        {
            allowCreation.TrySetResult(true);
        }
    }

    [Fact]
    public async Task Should_Not_Close_A_Consumer_While_It_Is_Being_Consumed()
    {
        using var consumerFake = new KafkaConsumerFake();
        var pool = new TestConsumerPool();
        pool.SetConsumer(() => consumerFake.Consumer);

        using var messageConsumer = new TestKafkaMessageConsumer(pool);
        messageConsumer.OnMessageReceived(_ => Task.CompletedTask);
        messageConsumer.Initialize("TestTopic", "TestGroup");

        await consumerFake.ConsumeStarted.Task.WaitAsync(KafkaTestHelper.Timeout);
        var holdAfterCancel = KafkaTestHelper.NewSignal();
        consumerFake.HoldAfterCancel = holdAfterCancel;

        try
        {
            var disposePool = Task.Run(pool.Dispose);
            await consumerFake.ConsumeCanceled.Task.WaitAsync(KafkaTestHelper.Timeout);
            await Task.Delay(200);

            disposePool.IsCompleted.ShouldBeFalse();
            consumerFake.ReleaseSteps.ShouldBeEmpty();

            holdAfterCancel.SetResult(true);
            await disposePool.WaitAsync(KafkaTestHelper.Timeout);

            consumerFake.ReleaseSteps.ShouldBe(new[] { "Unsubscribe", "Close", "Dispose" });
            consumerFake.ReleasedWhileConsuming.ShouldBeFalse();
        }
        finally
        {
            // Released before the message consumer is disposed, which waits for the consuming to stop.
            holdAfterCancel.TrySetResult(true);
        }
    }

    [Fact]
    public async Task Should_Return_When_The_Pool_And_The_Message_Consumer_Stop_It_At_The_Same_Time()
    {
        using var consumerFake = new KafkaConsumerFake();
        var pool = new TestConsumerPool();
        pool.SetConsumer(() => consumerFake.Consumer);

        var holdTick = KafkaTestHelper.NewSignal();
        var messageConsumer = new TestKafkaMessageConsumer(pool)
        {
            HoldTick = holdTick
        };
        messageConsumer.OnMessageReceived(_ => Task.CompletedTask);
        messageConsumer.Initialize("TestTopic", "TestGroup");

        try
        {
            await messageConsumer.TickHeld.Task.WaitAsync(KafkaTestHelper.Timeout);
            await consumerFake.ConsumeStarted.Task.WaitAsync(KafkaTestHelper.Timeout);

            // The pool stops the message consumer first and waits for the timer tick,
            // then the message consumer is disposed and waits for the same timer tick.
            var disposePool = Task.Run(pool.Dispose);
            await consumerFake.ConsumeCanceled.Task.WaitAsync(KafkaTestHelper.Timeout);
            var disposeMessageConsumer = Task.Run(messageConsumer.Dispose);
            await messageConsumer.DisposeStarted.Task.WaitAsync(KafkaTestHelper.Timeout);
            await Task.Delay(200);

            disposePool.IsCompleted.ShouldBeFalse();
            disposeMessageConsumer.IsCompleted.ShouldBeFalse();

            holdTick.SetResult(true);

            await Task.WhenAll(disposePool, disposeMessageConsumer).WaitAsync(KafkaTestHelper.Timeout);
            consumerFake.ReleaseSteps.ShouldBe(new[] { "Unsubscribe", "Close", "Dispose" });
            consumerFake.ReleasedWhileConsuming.ShouldBeFalse();
        }
        finally
        {
            holdTick.TrySetResult(true);
        }
    }
}
