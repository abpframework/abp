using System;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Testing;
using Volo.Abp.Uow;
using Xunit;

namespace Volo.Abp.EventBus.Distributed;

public class LocalDistributedEventBus_MultipleOutboxes_Test : AbpIntegratedTest<EventBusMultipleOutboxesTestModule>
{
    private readonly IDistributedEventBus _distributedEventBus;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly FakeEventOutbox _firstOutbox;
    private readonly SecondFakeEventOutbox _secondOutbox;

    public LocalDistributedEventBus_MultipleOutboxes_Test()
    {
        _distributedEventBus = GetRequiredService<LocalDistributedEventBus>();
        _unitOfWorkManager = GetRequiredService<IUnitOfWorkManager>();
        _firstOutbox = GetRequiredService<FakeEventOutbox>();
        _secondOutbox = GetRequiredService<SecondFakeEventOutbox>();
    }

    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    [Fact]
    public async Task Should_Write_The_Event_Name_Of_A_Dynamic_Event_To_Every_Outbox()
    {
        var eventName = "TestEvent-" + Guid.NewGuid().ToString("N");

        using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
        {
            await _distributedEventBus.PublishAsync(eventName, new { Value = 1 });
            await uow.CompleteAsync();
        }

        _firstOutbox.Events.ShouldHaveSingleItem().EventName.ShouldBe(eventName);
        _secondOutbox.Events.ShouldHaveSingleItem().EventName.ShouldBe(eventName);
    }
}
