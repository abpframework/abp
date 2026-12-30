using System;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using NSubstitute;
using Shouldly;
using Volo.Abp.ExceptionHandling;
using Xunit;

namespace Volo.Abp.AzureServiceBus;

public class AzureServiceBusMessageConsumer_Tests
{
    [Fact]
    public async Task Should_Notify_The_Error_When_The_Processor_Can_Not_Be_Started()
    {
        var exceptionNotifier = Substitute.For<IExceptionNotifier>();
        var processorPool = Substitute.For<IProcessorPool>();
        processorPool.GetAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns<Task<ServiceBusProcessor>>(_ => throw new InvalidOperationException("Can't create the subscription"));

        var consumer = new TestAzureServiceBusMessageConsumer(exceptionNotifier, processorPool);
        consumer.OnMessageReceived(_ => Task.CompletedTask);

        await consumer.StartAsync();

        await exceptionNotifier.Received(1).NotifyAsync(Arg.Is<ExceptionNotificationContext>(x => x.Exception is InvalidOperationException));
    }

    [Fact]
    public async Task Should_Start_The_Processor_And_Complete()
    {
        var processor = Substitute.For<ServiceBusProcessor>();
        var processorPool = Substitute.For<IProcessorPool>();
        processorPool.GetAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(processor);

        var consumer = new TestAzureServiceBusMessageConsumer(Substitute.For<IExceptionNotifier>(), processorPool);
        consumer.OnMessageReceived(_ => Task.CompletedTask);

        var startTask = consumer.StartAsync();
        (await Task.WhenAny(startTask, Task.Delay(TimeSpan.FromSeconds(5)))).ShouldBe(startTask);
        await startTask;

        await processor.Received(1).StartProcessingAsync();
    }

    private class TestAzureServiceBusMessageConsumer : AzureServiceBusMessageConsumer
    {
        public TestAzureServiceBusMessageConsumer(IExceptionNotifier exceptionNotifier, IProcessorPool processorPool)
            : base(exceptionNotifier, processorPool)
        {
        }

        public Task StartAsync()
        {
            return StartProcessingAsync();
        }
    }
}
