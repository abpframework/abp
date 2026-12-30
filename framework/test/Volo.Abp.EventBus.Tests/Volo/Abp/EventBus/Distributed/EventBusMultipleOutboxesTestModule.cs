using Volo.Abp.Modularity;

namespace Volo.Abp.EventBus.Distributed;

[DependsOn(typeof(EventBusTestModule))]
public class EventBusMultipleOutboxesTestModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpDistributedEventBusOptions>(options =>
        {
            options.Outboxes.Configure("First", config =>
            {
                config.ImplementationType = typeof(FakeEventOutbox);
                config.IsSendingEnabled = false;
            });

            options.Outboxes.Configure("Second", config =>
            {
                config.ImplementationType = typeof(SecondFakeEventOutbox);
                config.IsSendingEnabled = false;
            });
        });
    }
}
