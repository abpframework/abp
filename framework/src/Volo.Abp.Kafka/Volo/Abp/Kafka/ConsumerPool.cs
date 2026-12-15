using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace Volo.Abp.Kafka;

public class ConsumerPool : IConsumerPool, ISingletonDependency
{
    protected AbpKafkaOptions Options { get; }

    protected ConcurrentDictionary<string, Lazy<IConsumer<string, byte[]>>> Consumers { get; }

    protected TimeSpan TotalDisposeWaitDuration { get; set; } = TimeSpan.FromSeconds(10);

    public ILogger<ConsumerPool> Logger { get; set; }

    private volatile bool _isDisposed;

    private HashSet<IConsumer<string, byte[]>>? _disposingConsumers;

    public ConsumerPool(IOptions<AbpKafkaOptions> options)
    {
        Options = options.Value;

        Consumers = new ConcurrentDictionary<string, Lazy<IConsumer<string, byte[]>>>();
        Logger = new NullLogger<ConsumerPool>();
    }

    public virtual IConsumer<string, byte[]> Get(string groupId, string? connectionName = null)
    {
        if (_isDisposed)
        {
            throw new ObjectDisposedException(nameof(ConsumerPool));
        }

        connectionName ??= KafkaConnections.DefaultConnectionName;

        var consumer = Consumers.GetOrAdd(
            connectionName, connection => new Lazy<IConsumer<string, byte[]>>(() =>
            {
                var config = new ConsumerConfig(Options.Connections.GetOrDefault(connection).ToDictionary(k => k.Key, v => v.Value))
                {
                    GroupId = groupId,
                    EnableAutoCommit = false
                };

                Options.ConfigureConsumer?.Invoke(config);
                return new ConsumerBuilder<string, byte[]>(config).Build();
            })
        ).Value;

        // The pool may have started being disposed while the consumer was being created.
        if (_isDisposed)
        {
            CloseIfNotDisposing(consumer);
            throw new ObjectDisposedException(nameof(ConsumerPool));
        }

        return consumer;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        lock (Consumers)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
        }

        var poolDisposeStopwatch = Stopwatch.StartNew();

        // Wait for the message consumers that are getting a Kafka consumer from this pool, so the Kafka consumers they create are closed below.
        // A Kafka consumer created after that is closed by the Get method that created it.
        SpinWait.SpinUntil(
            () => !KafkaMessageConsumer.GetMessageConsumers().Any(messageConsumer => messageConsumer.IsGettingConsumer && ReferenceEquals(messageConsumer.Pool, this)),
            TotalDisposeWaitDuration);

        List<IConsumer<string, byte[]>> kafkaConsumers;
        lock (Consumers)
        {
            kafkaConsumers = Consumers
                .Where(consumer => consumer.Value.IsValueCreated)
                .Select(consumer => consumer.Value.Value)
                .ToList();

            _disposingConsumers = new HashSet<IConsumer<string, byte[]>>(kafkaConsumers);
        }

        if (!kafkaConsumers.Any())
        {
            Logger.LogDebug($"Disposed consumer pool with no consumers in the pool.");
            Consumers.Clear();
            return;
        }

        Logger.LogInformation($"Disposing consumer pool ({kafkaConsumers.Count} consumers).");

        var messageConsumers = KafkaMessageConsumer.GetMessageConsumers()
            .Where(messageConsumer => messageConsumer.KafkaConsumer != null && kafkaConsumers.Contains(messageConsumer.KafkaConsumer))
            .ToList();

        var remainingWaitDuration = TotalDisposeWaitDuration > poolDisposeStopwatch.Elapsed
            ? TotalDisposeWaitDuration.Subtract(poolDisposeStopwatch.Elapsed)
            : TimeSpan.Zero;

        var consumersInUse = StopMessageConsumers(messageConsumers, remainingWaitDuration);

        foreach (var kafkaConsumer in kafkaConsumers)
        {
            if (consumersInUse.TryGetValue(kafkaConsumer, out var consumingTasks))
            {
                Task.WhenAll(consumingTasks).ContinueWith(_ => CloseConsumer(kafkaConsumer), TaskScheduler.Default);
                continue;
            }

            CloseConsumer(kafkaConsumer);
        }

        poolDisposeStopwatch.Stop();

        Logger.LogInformation(
            $"Disposed Kafka Consumer Pool ({kafkaConsumers.Count} consumers in {poolDisposeStopwatch.Elapsed.TotalMilliseconds:0.00} ms, " +
            $"{consumersInUse.Count} of them will be closed after the message consumers consuming from them stop).");

        if (poolDisposeStopwatch.Elapsed.TotalSeconds > 5.0)
        {
            Logger.LogWarning(
                $"Disposing Kafka Consumer Pool got time greather than expected: {poolDisposeStopwatch.Elapsed.TotalMilliseconds:0.00} ms.");
        }

        Consumers.Clear();
    }

    private void CloseIfNotDisposing(IConsumer<string, byte[]> consumer)
    {
        lock (Consumers)
        {
            // Not enumerated yet: the Dispose method will close it.
            if (_disposingConsumers == null || !_disposingConsumers.Add(consumer))
            {
                return;
            }
        }

        CloseConsumer(consumer);
    }

    private void CloseConsumer(IConsumer<string, byte[]> consumer)
    {
        // Each step is tried separately, so a failing step does not prevent releasing the consumer.
        try
        {
            consumer.Unsubscribe();
        }
        catch (Exception ex)
        {
            Logger.LogException(ex, LogLevel.Warning);
        }

        try
        {
            consumer.Close();
        }
        catch (Exception ex)
        {
            Logger.LogException(ex, LogLevel.Warning);
        }

        try
        {
            consumer.Dispose();
        }
        catch (Exception ex)
        {
            Logger.LogException(ex, LogLevel.Warning);
        }
    }

    /// <summary>
    /// Closing a Kafka consumer while another thread is still consuming from it can hang forever or crash the process.
    /// Returns the Kafka consumers that are still in use after the wait, with the tasks consuming from them.
    /// </summary>
    private static Dictionary<IConsumer<string, byte[]>, List<Task>> StopMessageConsumers(List<KafkaMessageConsumer> messageConsumers, TimeSpan waitDuration)
    {
        var consumersInUse = new Dictionary<IConsumer<string, byte[]>, List<Task>>();

        foreach (var messageConsumer in messageConsumers)
        {
            messageConsumer.RequestStop();
        }

        var stopwatch = Stopwatch.StartNew();
        foreach (var messageConsumer in messageConsumers)
        {
            var remainingWaitDuration = waitDuration > stopwatch.Elapsed
                ? waitDuration.Subtract(stopwatch.Elapsed)
                : TimeSpan.Zero;

            if (messageConsumer.WaitForStop(remainingWaitDuration) || messageConsumer.KafkaConsumer == null)
            {
                continue;
            }

            if (!consumersInUse.TryGetValue(messageConsumer.KafkaConsumer, out var consumingTasks))
            {
                consumingTasks = new List<Task>();
                consumersInUse[messageConsumer.KafkaConsumer] = consumingTasks;
            }

            consumingTasks.Add(messageConsumer.ConsumingTask);
        }

        return consumersInUse;
    }
}
