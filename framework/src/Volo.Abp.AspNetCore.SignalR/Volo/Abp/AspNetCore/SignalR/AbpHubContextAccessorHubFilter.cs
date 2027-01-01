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

    public virtual async Task OnConnectedAsync(HubLifetimeContext context, Func<HubLifetimeContext, Task> next)
    {
        // The client can leave while the connection starts: a prerendered Blazor Server component closes its connection within milliseconds.
        using (UseNoneCancellationTokenIfNotOverridden(context.ServiceProvider))
        {
            await next(context);
        }
    }

    public virtual async Task OnDisconnectedAsync(HubLifetimeContext context, Exception? exception, Func<HubLifetimeContext, Exception?, Task> next)
    {
        // The request token can already be canceled when the connection ends, or be canceled while the connection ends.
        using (UseNoneCancellationTokenIfNotOverridden(context.ServiceProvider))
        {
            await next(context, exception);
        }
    }

    /// <summary>
    /// Does not let the request token cancel the work done while a connection starts or ends, such as reading permissions from the cache.
    /// A token that the application set for this work is kept.
    /// </summary>
    private static IDisposable? UseNoneCancellationTokenIfNotOverridden(IServiceProvider serviceProvider)
    {
        var cancellationTokenOverrideScopeProvider = serviceProvider.GetRequiredService<IAmbientScopeProvider<CancellationTokenOverride>>();
        return cancellationTokenOverrideScopeProvider.GetValue(CancellationTokenProviderBase.CancellationTokenOverrideContextKey) != null
            ? null
            : serviceProvider.GetRequiredService<ICancellationTokenProvider>().Use(CancellationToken.None);
    }
}
