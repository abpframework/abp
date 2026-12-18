using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Volo.Abp.AzureServiceBus;
using Volo.Abp.Modularity;

namespace Volo.Abp.EventBus.Azure;

[DependsOn(
    typeof(AbpEventBusModule),
    typeof(AbpAzureServiceBusModule)
)]
public class AbpEventBusAzureModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var configuration = context.Services.GetConfiguration();

        Configure<AbpAzureEventBusOptions>(configuration.GetSection("Azure:EventBus"));

        context.Services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<AbpAzureEventBusOptions>, AbpAzureEventBusOptionsValidator>());
    }

    public override async Task OnApplicationInitializationAsync(ApplicationInitializationContext context)
    {
        if (ValidateEventTopicMap(context))
        {
            await context.ServiceProvider.GetRequiredService<AzureDistributedEventBus>().InitializeAsync();
        }
    }

    public override void OnApplicationInitialization(ApplicationInitializationContext context)
    {
        if (ValidateEventTopicMap(context))
        {
            context.ServiceProvider.GetRequiredService<AzureDistributedEventBus>().Initialize();
        }
    }

    /// <summary>
    /// Validates the event topic map and returns whether the Service Bus should be initialized.
    /// </summary>
    protected virtual bool ValidateEventTopicMap(ApplicationInitializationContext context)
    {
        var options = context.ServiceProvider.GetRequiredService<IOptions<AbpAzureEventBusOptions>>().Value;

        if (options.EventTopicMap.Any())
        {
            context.ServiceProvider.GetRequiredService<AzureDistributedEventBus>().ValidateEventTopicMap();
        }

        return !options.IsServiceBusDisabled;
    }
}
