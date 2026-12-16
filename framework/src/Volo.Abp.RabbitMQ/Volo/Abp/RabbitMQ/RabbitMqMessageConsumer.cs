using JetBrains.Annotations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.ExceptionHandling;
using Volo.Abp.Threading;

namespace Volo.Abp.RabbitMQ;

public class RabbitMqMessageConsumer : IRabbitMqMessageConsumer, ITransientDependency, IDisposable
{
    public ILogger<RabbitMqMessageConsumer> Logger { get; set; }

    protected IConnectionPool ConnectionPool { get; }

    protected IExceptionNotifier ExceptionNotifier { get; }

    protected AbpAsyncTimer Timer { get; }

    protected ExchangeDeclareConfiguration Exchange { get; private set; } = default!;

    protected QueueDeclareConfiguration Queue { get; private set; } = default!;

    protected string? ConnectionName { get; private set; }

    protected ConcurrentBag<Func<IChannel, BasicDeliverEventArgs, Task>> Callbacks { get; }

    protected IChannel? Channel { get; private set; }

    protected ConcurrentQueue<QueueBindCommand> QueueBindCommands { get; }

    protected SemaphoreSlim Semaphore = new SemaphoreSlim(1, 1);

    private readonly TaskCompletionSource<bool> _callbackRegistered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly TaskCompletionSource<bool> _disposing = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

    public RabbitMqMessageConsumer(
        IConnectionPool connectionPool,
        AbpAsyncTimer timer,
        IExceptionNotifier exceptionNotifier)
    {
        ConnectionPool = connectionPool;
        Timer = timer;
        ExceptionNotifier = exceptionNotifier;
        Logger = NullLogger<RabbitMqMessageConsumer>.Instance;

        QueueBindCommands = new ConcurrentQueue<QueueBindCommand>();
        Callbacks = new ConcurrentBag<Func<IChannel, BasicDeliverEventArgs, Task>>();

        Timer.Period = 5000; //5 sec.
        Timer.Elapsed = Timer_Elapsed;
        Timer.RunOnStart = true;
    }

    public void Initialize(
        [NotNull] ExchangeDeclareConfiguration exchange,
        [NotNull] QueueDeclareConfiguration queue,
        string? connectionName = null)
    {
        Exchange = Check.NotNull(exchange, nameof(exchange));
        Queue = Check.NotNull(queue, nameof(queue));
        ConnectionName = connectionName;
        Timer.Start();
    }

    public virtual async Task BindAsync(string routingKey)
    {
        QueueBindCommands.Enqueue(new QueueBindCommand(QueueBindType.Bind, routingKey));
        await TrySendQueueBindCommandsAsync();
    }

    public virtual async Task UnbindAsync(string routingKey)
    {
        QueueBindCommands.Enqueue(new QueueBindCommand(QueueBindType.Unbind, routingKey));
        await TrySendQueueBindCommandsAsync();
    }

    protected virtual async Task TrySendQueueBindCommandsAsync()
    {
        try
        {
            while (!QueueBindCommands.IsEmpty)
            {
                if (Channel == null || Channel.IsClosed)
                {
                    return;
                }

                using (await Semaphore.LockAsync())
                {
                    if (QueueBindCommands.TryPeek(out var command))
                    {
                        switch (command.Type)
                        {
                            case QueueBindType.Bind:
                                await Channel.QueueBindAsync(
                                    queue: Queue.QueueName,
                                    exchange: Exchange.ExchangeName,
                                    routingKey: command.RoutingKey
                                );
                                break;
                            case QueueBindType.Unbind:
                                await Channel.QueueUnbindAsync(
                                    queue: Queue.QueueName,
                                    exchange: Exchange.ExchangeName,
                                    routingKey: command.RoutingKey
                                );
                                break;
                            default:
                                throw new AbpException($"Unknown {nameof(QueueBindType)}: {command.Type}");
                        }

                        QueueBindCommands.TryDequeue(out command);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Logger.LogException(ex, LogLevel.Warning);
            await ExceptionNotifier.NotifyAsync(ex, logLevel: LogLevel.Warning);
        }
    }

    public virtual void OnMessageReceived(Func<IChannel, BasicDeliverEventArgs, Task> callback)
    {
        Callbacks.Add(callback);
        _callbackRegistered.TrySetResult(true);
    }

    protected virtual async Task Timer_Elapsed(AbpAsyncTimer timer)
    {
        if (Channel == null || Channel.IsOpen == false)
        {
            await TryCreateChannelAsync();
            await TrySendQueueBindCommandsAsync();
        }
    }

    protected virtual async Task TryCreateChannelAsync()
    {
        await DisposeChannelAsync();

        try
        {
            Channel = await (await ConnectionPool
                .GetAsync(ConnectionName))
                .CreateChannelAsync();

            await Channel.ExchangeDeclareAsync(
                exchange: Exchange.ExchangeName,
                type: Exchange.Type,
                durable: Exchange.Durable,
                autoDelete: Exchange.AutoDelete,
                arguments: Exchange.Arguments
            );

            await Channel.QueueDeclareAsync(
                queue: Queue.QueueName,
                durable: Queue.Durable,
                exclusive: Queue.Exclusive,
                autoDelete: Queue.AutoDelete,
                arguments: Queue.Arguments
            );

            if (Queue.PrefetchCount.HasValue)
            {
                await Channel.BasicQosAsync(0, Queue.PrefetchCount.Value, false);
            }

            // Bind the queue before waiting, so messages published in the meantime are routed to it.
            await TrySendQueueBindCommandsAsync();

            // Messages received before a callback is registered would be acknowledged without being handled.
            await Task.WhenAny(_callbackRegistered.Task, _disposing.Task);
            if (_disposing.Task.IsCompleted)
            {
                return;
            }

            var consumer = new AsyncEventingBasicConsumer(Channel);
            consumer.ReceivedAsync += HandleIncomingMessageAsync;

            await Channel.BasicConsumeAsync(
                queue: Queue.QueueName,
                autoAck: false,
                consumer: consumer
            );
        }
        catch (Exception ex)
        {
            Logger.LogException(ex, LogLevel.Warning);
            await ExceptionNotifier.NotifyAsync(ex, logLevel: LogLevel.Warning);
        }
    }

    protected virtual async Task HandleIncomingMessageAsync(object sender, BasicDeliverEventArgs basicDeliverEventArgs)
    {
        try
        {
            foreach (var callback in Callbacks)
            {
                await callback(Channel!, basicDeliverEventArgs);
            }

            if (Channel != null)
            {
                await Channel.BasicAckAsync(basicDeliverEventArgs.DeliveryTag, multiple: false);
            }
        }
        catch (Exception ex)
        {
            try
            {
                if (Channel != null)
                {
                    await Channel.BasicNackAsync(
                        basicDeliverEventArgs.DeliveryTag,
                        multiple: false,
                        requeue: true
                    );
                }
            }
            // ReSharper disable once EmptyGeneralCatchClause
            catch { }

            Logger.LogException(ex);
            await ExceptionNotifier.NotifyAsync(ex);
        }
    }

    protected virtual async Task DisposeChannelAsync()
    {
        if (Channel == null)
        {
            return;
        }

        try
        {
            Channel.Dispose();
        }
        catch (Exception ex)
        {
            Logger.LogException(ex, LogLevel.Warning);
            await ExceptionNotifier.NotifyAsync(ex, logLevel: LogLevel.Warning);
        }
    }

    protected virtual void DisposeChannel()
    {
        if (Channel == null)
        {
            return;
        }

        try
        {
            Channel.Dispose();
        }
        catch (Exception ex)
        {
            Logger.LogException(ex, LogLevel.Warning);
            AsyncHelper.RunSync(() => ExceptionNotifier.NotifyAsync(ex, logLevel: LogLevel.Warning));
        }
    }

    public virtual void Dispose()
    {
        // Release a timer tick that is waiting for a callback, otherwise Timer.Stop() would wait for it forever.
        _disposing.TrySetResult(true);
        Timer.Stop();
        DisposeChannel();
    }

    protected class QueueBindCommand
    {
        public QueueBindType Type { get; }

        public string RoutingKey { get; }

        public QueueBindCommand(QueueBindType type, string routingKey)
        {
            Type = type;
            RoutingKey = routingKey;
        }
    }

    protected enum QueueBindType
    {
        Bind,
        Unbind
    }
}
