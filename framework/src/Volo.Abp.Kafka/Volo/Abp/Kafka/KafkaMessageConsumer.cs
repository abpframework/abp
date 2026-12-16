using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using JetBrains.Annotations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;
using Volo.Abp.ExceptionHandling;
using Volo.Abp.Threading;

namespace Volo.Abp.Kafka;

public class KafkaMessageConsumer : IKafkaMessageConsumer, ITransientDependency, IDisposable
{
    public ILogger<KafkaMessageConsumer> Logger { get; set; }

    protected IConsumerPool ConsumerPool { get; }

    protected IProducerPool ProducerPool { get; }

    protected IExceptionNotifier ExceptionNotifier { get; }

    protected AbpKafkaOptions Options { get; }

    protected AbpAsyncTimer Timer { get; }

    protected ConcurrentBag<Func<Message<string, byte[]>, Task>> Callbacks { get; }

    protected IConsumer<string, byte[]>? Consumer { get; private set; }

    protected string? ConnectionName { get; private set; }

    protected string GroupId { get; private set; } = default!;

    protected string TopicName { get; private set; } = default!;

    private readonly TaskCompletionSource<bool> _callbackRegistered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

    private static readonly TimeSpan StopConsumingTimeout = TimeSpan.FromSeconds(10);

    private static readonly ConcurrentDictionary<KafkaMessageConsumer, bool> MessageConsumers = new ConcurrentDictionary<KafkaMessageConsumer, bool>();

    private volatile bool _isGettingConsumer;

    private readonly object _stopSyncObj = new object();

    private readonly CancellationTokenSource _stoppingTokenSource = new CancellationTokenSource();

    private Task _consumingTask = Task.CompletedTask;

    public KafkaMessageConsumer(
        IConsumerPool consumerPool,
        IExceptionNotifier exceptionNotifier,
        IOptions<AbpKafkaOptions> options,
        IProducerPool producerPool,
        AbpAsyncTimer timer)
    {
        ConsumerPool = consumerPool;
        ExceptionNotifier = exceptionNotifier;
        ProducerPool = producerPool;
        Timer = timer;
        Options = options.Value;
        Logger = NullLogger<KafkaMessageConsumer>.Instance;

        Callbacks = new ConcurrentBag<Func<Message<string, byte[]>, Task>>();

        Timer.Period = 5000; //5 sec.
        Timer.Elapsed = Timer_Elapsed;
        Timer.RunOnStart = true;
    }

    public virtual void Initialize(
        [NotNull] string topicName,
        [NotNull] string groupId,
        string? connectionName = null)
    {
        Check.NotNull(topicName, nameof(topicName));
        Check.NotNull(groupId, nameof(groupId));
        TopicName = topicName;
        ConnectionName = connectionName ?? KafkaConnections.DefaultConnectionName;
        GroupId = groupId;
        Timer.Start();
    }

    public virtual void OnMessageReceived(Func<Message<string, byte[]>, Task> callback)
    {
        Callbacks.Add(callback);
        _callbackRegistered.TrySetResult(true);
    }

    protected virtual async Task Timer_Elapsed(AbpAsyncTimer timer)
    {
        if (_stoppingTokenSource.IsCancellationRequested)
        {
            return;
        }

        if (Consumer == null)
        {
            await CreateTopicAsync();
            Consume();
        }
    }

    protected virtual async Task CreateTopicAsync()
    {
        using (var adminClient = new AdminClientBuilder(Options.Connections.GetOrDefault(ConnectionName)).Build())
        {
            var topic = new TopicSpecification
            {
                Name = TopicName,
                NumPartitions = 1,
                ReplicationFactor = 1
            };

            Options.ConfigureTopic?.Invoke(topic);

            try
            {
                await adminClient.CreateTopicsAsync(new[] { topic });
            }
            catch (CreateTopicsException e)
            {
                if (e.Results.Any(x => x.Error.Code != ErrorCode.TopicAlreadyExists))
                {
                    throw;
                }
            }
        }
    }

    protected virtual void Consume()
    {
        // Tracked before getting the Kafka consumer, so a pool being disposed can wait for it and stop it before closing the Kafka consumer.
        _isGettingConsumer = true;
        MessageConsumers.TryAdd(this, true);
        try
        {
            Consumer = ConsumerPool.Get(GroupId, ConnectionName);
        }
        catch (ObjectDisposedException ex)
        {
            MessageConsumers.TryRemove(this, out _);
            RequestStop();
            Logger.LogWarning(ex, $"The Kafka message consumer of the topic {TopicName} is stopped because the consumer pool is disposed.");
            return;
        }
        catch
        {
            MessageConsumers.TryRemove(this, out _);
            throw;
        }
        finally
        {
            _isGettingConsumer = false;
        }

        _consumingTask = Task.Factory.StartNew(async () =>
        {
            // Messages received before a callback is registered would be committed without being handled.
            await Task.WhenAny(_callbackRegistered.Task, Task.Delay(Timeout.Infinite, _stoppingTokenSource.Token));
            if (_stoppingTokenSource.IsCancellationRequested)
            {
                return;
            }

            Consumer.Subscribe(TopicName);

            while (!_stoppingTokenSource.IsCancellationRequested)
            {
                try
                {
                    var consumeResult = Consumer.Consume(_stoppingTokenSource.Token);

                    if (consumeResult.IsPartitionEOF)
                    {
                        continue;
                    }

                    await HandleIncomingMessage(consumeResult);
                }
                catch (OperationCanceledException) when (_stoppingTokenSource.IsCancellationRequested)
                {
                    break;
                }
                catch (ConsumeException ex)
                {
                    Logger.LogException(ex, LogLevel.Warning);
                    await ExceptionNotifier.NotifyAsync(ex, logLevel: LogLevel.Warning);
                }
            }
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).Unwrap();

        _consumingTask.ContinueWith(task => MessageConsumers.TryRemove(this, out _), TaskScheduler.Default);
    }

    protected virtual async Task HandleIncomingMessage(ConsumeResult<string, byte[]> consumeResult)
    {
        try
        {
            foreach (var callback in Callbacks)
            {
                await callback(consumeResult.Message);
            }
        }
        catch (Exception ex)
        {
            Logger.LogException(ex);
            await ExceptionNotifier.NotifyAsync(ex);
        }
        finally
        {
            Consumer?.Commit(consumeResult);
        }
    }

    internal IConsumer<string, byte[]>? KafkaConsumer => Consumer;

    internal Task ConsumingTask => _consumingTask;

    internal bool IsGettingConsumer => _isGettingConsumer;

    internal IConsumerPool Pool => ConsumerPool;

    /// <summary>
    /// The message consumers are tracked independently of the <see cref="IConsumerPool"/> implementation,
    /// so a pool can stop the message consumers using its Kafka consumers even when it is overridden or wrapped by another pool.
    /// </summary>
    internal static List<KafkaMessageConsumer> GetMessageConsumers()
    {
        return MessageConsumers.Keys.ToList();
    }

    /// <summary>
    /// Requests the consuming loop to stop without waiting for it.
    /// The underlying Kafka consumer is owned by the <see cref="IConsumerPool"/> and is not closed here.
    /// </summary>
    internal void RequestStop()
    {
        _stoppingTokenSource.Cancel();
    }

    /// <summary>
    /// Returns false if the consuming loop is still running after the timeout,
    /// for example when a handler of the current message is itself waiting for the application to stop.
    /// </summary>
    internal bool WaitForStop(TimeSpan timeout)
    {
        // The pool and the message consumer itself may stop it at the same time, and AbpAsyncTimer.Stop wakes up only one waiter.
        lock (_stopSyncObj)
        {
            Timer.Stop();
        }

        try
        {
            if (_consumingTask.Wait(timeout))
            {
                return true;
            }

            Logger.LogWarning($"The Kafka message consumer of the topic {TopicName} did not stop in {timeout.TotalSeconds} seconds.");
            return false;
        }
        catch (Exception ex)
        {
            Logger.LogException(ex, LogLevel.Warning);
            return true;
        }
    }

    public virtual void Dispose()
    {
        RequestStop();
        if (WaitForStop(StopConsumingTimeout))
        {
            Consumer = null;
        }
    }
}
