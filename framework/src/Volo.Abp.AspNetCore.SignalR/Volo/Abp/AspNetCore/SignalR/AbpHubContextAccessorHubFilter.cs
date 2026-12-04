using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Threading;

namespace Volo.Abp.AspNetCore.SignalR;

public class AbpHubContextAccessorHubFilter : IHubFilter
{
    public virtual async ValueTask<object?> InvokeMethodAsync(HubInvocationContext invocationContext, Func<HubInvocationContext, ValueTask<object?>> next)
    {
        var hubContextAccessor = invocationContext.ServiceProvider.GetRequiredService<IAbpHubContextAccessor>();
        using (hubContextAccessor.Change(new AbpHubContext(
                   invocationContext.ServiceProvider,
                   invocationContext.Hub,
                   invocationContext.HubMethod,
                   invocationContext.HubMethodArguments)))
        {
            return await next(invocationContext);
        }
    }

    public virtual async Task OnDisconnectedAsync(HubLifetimeContext context, Exception? exception, Func<HubLifetimeContext, Exception?, Task> next)
    {
        // The request token can already be canceled when the connection ends, or be canceled while the connection ends.
        // Do not let it cancel the work done while the connection ends, such as reading permissions from the cache.
        // A token that the application set for this work is kept.
        var cancellationTokenOverrideScopeProvider = context.ServiceProvider.GetRequiredService<IAmbientScopeProvider<CancellationTokenOverride>>();
        if (cancellationTokenOverrideScopeProvider.GetValue(CancellationTokenProviderBase.CancellationTokenOverrideContextKey) != null)
        {
            await next(context, exception);
            return;
        }

        using (context.ServiceProvider.GetRequiredService<ICancellationTokenProvider>().Use(CancellationToken.None))
        {
            await next(context, exception);
        }
    }
}
