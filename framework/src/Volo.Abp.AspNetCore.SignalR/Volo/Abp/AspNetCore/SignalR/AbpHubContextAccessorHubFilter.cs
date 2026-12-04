using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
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
        // The request token may already be canceled when the connection ends.
        // Do not let it cancel the work done while the connection ends, such as reading permissions from the cache.
        // A token that the application set for this work is kept.
        var cancellationTokenProvider = context.ServiceProvider.GetRequiredService<ICancellationTokenProvider>();
        var requestAborted = context.ServiceProvider.GetService<IHttpContextAccessor>()?.HttpContext?.RequestAborted;
        if (requestAborted == null ||
            !requestAborted.Value.IsCancellationRequested ||
            cancellationTokenProvider.Token != requestAborted.Value)
        {
            await next(context, exception);
            return;
        }

        using (cancellationTokenProvider.Use(CancellationToken.None))
        {
            await next(context, exception);
        }
    }
}
