#nullable enable

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Volo.Abp.ExceptionHandling;
using Volo.Abp.Threading;

namespace Volo.Abp.Kafka;

internal static class KafkaTestHelper
{
    /// <summary>
    /// Shorter than the 10 seconds the consumer pool and the message consumer wait for each other,
    /// so a test fails instead of passing after one of them gives up waiting.
    /// </summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public static TaskCompletionSource<bool> NewSignal()
    {
        return new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}

/// <summary>
/// A Kafka consumer with no messages: consuming blocks until it is canceled.
/// </summary>
internal sealed class KafkaConsumerFake : IDisposable
{
    private readonly ManualResetEventSlim _released = new ManualResetEventSlim();

    private volatile bool _isConsuming;

    private readonly ConcurrentQueue<string> _releaseSteps = new ConcurrentQueue<string>();

    public IConsumer<string, byte[]> Consumer { get; }

    public TaskCompletionSource<bool> ConsumeStarted { get; } = KafkaTestHelper.NewSignal();

    public TaskCompletionSource<bool> ConsumeCanceled { get; } = KafkaTestHelper.NewSignal();

    /// <summary>
    /// When set, the consuming waits for it after being canceled, as if it was still running.
    /// </summary>
    public TaskCompletionSource<bool>? HoldAfterCancel { get; set; }

    /// <summary>
    /// The calls of Unsubscribe, Close and Dispose, in order.
    /// </summary>
    public string[] ReleaseSteps => _releaseSteps.ToArray();

    public bool ReleasedWhileConsuming { get; private set; }

    public KafkaConsumerFake()
    {
        Consumer = Substitute.For<IConsumer<string, byte[]>>();

        Consumer
            .Consume(Arg.Any<CancellationToken>())
            .Returns(new Func<NSubstitute.Core.CallInfo, ConsumeResult<string, byte[]>>(callInfo =>
            {
                _isConsuming = true;
                ConsumeStarted.TrySetResult(true);

                var cancellationToken = callInfo.Arg<CancellationToken>();
                try
                {
                    var signaled = WaitHandle.WaitAny(new[] { cancellationToken.WaitHandle, _released.WaitHandle }, KafkaTestHelper.Timeout);
                    if (signaled == WaitHandle.WaitTimeout)
                    {
                        // Reported to the test instead of being taken as a cancellation.
                        ConsumeCanceled.TrySetException(new TimeoutException("Consume did not receive cancellation."));
                        throw new TimeoutException("Consume did not receive cancellation.");
                    }

                    if (signaled == 0)
                    {
                        ConsumeCanceled.TrySetResult(true);
                        if (HoldAfterCancel != null && !HoldAfterCancel.Task.Wait(KafkaTestHelper.Timeout))
                        {
                            throw new TimeoutException("Consume was not released after the cancellation.");
                        }
                    }

                    throw new OperationCanceledException(cancellationToken);
                }
                finally
                {
                    _isConsuming = false;
                }
            }));

        Consumer.When(consumer => consumer.Unsubscribe()).Do(_ => RecordReleaseStep(nameof(IConsumer<string, byte[]>.Unsubscribe)));
        Consumer.When(consumer => consumer.Close()).Do(_ => RecordReleaseStep(nameof(IConsumer<string, byte[]>.Close)));
        Consumer.When(consumer => consumer.Dispose()).Do(_ => RecordReleaseStep(nameof(IConsumer<string, byte[]>.Dispose)));
    }

    private void RecordReleaseStep(string step)
    {
        if (_isConsuming)
        {
            ReleasedWhileConsuming = true;
        }

        _releaseSteps.Enqueue(step);
    }

    public void Dispose()
    {
        HoldAfterCancel?.TrySetResult(true);
        _released.Set();
    }
}

internal class TestKafkaMessageConsumer : KafkaMessageConsumer
{
    private int _completedTicks;

    public bool HasCallbacks => !Callbacks.IsEmpty;

    public bool HasConsumer => Consumer != null;

    public TaskCompletionSource<bool> FirstTickCompleted { get; } = KafkaTestHelper.NewSignal();

    public TaskCompletionSource<bool> ThirdTickCompleted { get; } = KafkaTestHelper.NewSignal();

    public TaskCompletionSource<bool> DisposeStarted { get; } = KafkaTestHelper.NewSignal();

    /// <summary>
    /// When set, the timer tick that started consuming waits for it before completing.
    /// </summary>
    public TaskCompletionSource<bool>? HoldTick { get; set; }

    public TaskCompletionSource<bool> TickHeld { get; } = KafkaTestHelper.NewSignal();

    public TestKafkaMessageConsumer(IConsumerPool consumerPool)
        : base(
            consumerPool,
            NullExceptionNotifier.Instance,
            Microsoft.Extensions.Options.Options.Create(new AbpKafkaOptions()),
            Substitute.For<IProducerPool>(),
            new AbpAsyncTimer())
    {
        Timer.Period = 50;
    }

    protected override Task CreateTopicAsync()
    {
        return Task.CompletedTask;
    }

    protected override async Task Timer_Elapsed(AbpAsyncTimer timer)
    {
        await base.Timer_Elapsed(timer);

        if (HoldTick != null && Consumer != null && TickHeld.TrySetResult(true))
        {
            await HoldTick.Task;
        }

        var completedTicks = Interlocked.Increment(ref _completedTicks);
        FirstTickCompleted.TrySetResult(true);
        if (completedTicks >= 3)
        {
            ThirdTickCompleted.TrySetResult(true);
        }
    }

    public override void Dispose()
    {
        DisposeStarted.TrySetResult(true);
        base.Dispose();
    }
}

internal class TestConsumerPool : ConsumerPool
{
    public TestConsumerPool()
        : base(Microsoft.Extensions.Options.Options.Create(new AbpKafkaOptions()))
    {
    }

    public void SetConsumer(Func<IConsumer<string, byte[]>> factory, string connectionName = KafkaConnections.DefaultConnectionName)
    {
        Consumers[connectionName] = new Lazy<IConsumer<string, byte[]>>(factory);
    }
}

internal class TestLogger<T> : ILogger<T>
{
    public ConcurrentQueue<(LogLevel LogLevel, Exception? Exception, string Message)> Entries { get; } = new ConcurrentQueue<(LogLevel, Exception?, string)>();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
    {
        return null;
    }

    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        Entries.Enqueue((logLevel, exception, formatter(state, exception)));
    }
}
