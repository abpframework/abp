using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Volo.Abp.Security.Claims;

namespace Volo.Abp.AspNetCore.SignalR.Authentication;

public class AbpAuthenticationHubFilter : IHubFilter
{
    // SignalR uses one context for a user of a connection, and creates a new one if the user is replaced.
    private static readonly ConditionalWeakTable<HubCallerContext, DynamicClaimsPrincipal> DynamicClaimsPrincipals = new();

    public virtual async ValueTask<object?> InvokeMethodAsync(HubInvocationContext invocationContext, Func<HubInvocationContext, ValueTask<object?>> next)
    {
        var currentPrincipalAccessor = invocationContext.ServiceProvider.GetRequiredService<ICurrentPrincipalAccessor>();
        var claimsPrincipal = await GetClaimsPrincipalAsync(invocationContext.ServiceProvider, invocationContext.Context, false);
        using (currentPrincipalAccessor.Change(claimsPrincipal!))
        {
            // SignalR has already authorized the invocation, but with the user of the connection.
            if (claimsPrincipal != null && !ReferenceEquals(claimsPrincipal, invocationContext.Context.User))
            {
                await CheckAuthorizationAsync(claimsPrincipal, invocationContext);
            }

            return await next(invocationContext);
        }
    }

    public virtual async Task OnConnectedAsync(HubLifetimeContext context, Func<HubLifetimeContext, Task> next)
    {
        var currentPrincipalAccessor = context.ServiceProvider.GetRequiredService<ICurrentPrincipalAccessor>();
        var claimsPrincipal = await GetClaimsPrincipalAsync(context.ServiceProvider, context.Context, true);
        using (currentPrincipalAccessor.Change(claimsPrincipal!))
        {
            // The connection request may have been authorized before the principal was refreshed.
            if (claimsPrincipal != null && !ReferenceEquals(claimsPrincipal, context.Context.User) &&
                !await IsHubAuthorizedAsync(claimsPrincipal, context.ServiceProvider, context.Context, context.Hub, context))
            {
                throw new HubException("Failed to connect to the hub because user is unauthorized");
            }

            await next(context);
        }
    }

    public virtual async Task OnDisconnectedAsync(HubLifetimeContext context, Exception? exception, Func<HubLifetimeContext, Exception?, Task> next)
    {
        // The connection can end without a request (for example, a long polling connection),
        // so there may be no current user. Use the user of the connection then.
        // A user that is already set is kept.
        var currentPrincipalAccessor = context.ServiceProvider.GetRequiredService<ICurrentPrincipalAccessor>();
        if (currentPrincipalAccessor.Principal?.Identity?.IsAuthenticated == true)
        {
            await next(context, exception);
            return;
        }

        using (currentPrincipalAccessor.Change(context.Context.User!))
        {
            await next(context, exception);
        }
    }

    /// <summary>
    /// Gets the principal with the dynamic claims, or the user of the connection if there are no dynamic claims.
    /// </summary>
    protected virtual async Task<ClaimsPrincipal?> GetClaimsPrincipalAsync(IServiceProvider serviceProvider, HubCallerContext hubCallerContext, bool skipCheckDynamicClaimsInterval)
    {
        await HandleDynamicClaimsPrincipalAsync(hubCallerContext.User, serviceProvider, hubCallerContext, skipCheckDynamicClaimsInterval);
        return DynamicClaimsPrincipals.TryGetValue(hubCallerContext, out var dynamicClaimsPrincipal)
            ? dynamicClaimsPrincipal.ClaimsPrincipal
            : hubCallerContext.User;
    }

    /// <summary>
    /// Checks the authorization of the hub and the hub method with the given principal.
    /// </summary>
    protected virtual async Task CheckAuthorizationAsync(ClaimsPrincipal claimsPrincipal, HubInvocationContext invocationContext)
    {
        if (!await IsHubAuthorizedAsync(claimsPrincipal, invocationContext.ServiceProvider, invocationContext.Context, invocationContext.Hub, invocationContext) ||
            !await IsHubMethodAuthorizedAsync(claimsPrincipal, invocationContext))
        {
            throw new HubException($"Failed to invoke '{invocationContext.HubMethodName}' because user is unauthorized");
        }
    }

    private static async Task<bool> IsHubAuthorizedAsync(ClaimsPrincipal claimsPrincipal, IServiceProvider serviceProvider, HubCallerContext hubCallerContext, Hub hub, object fallbackResource)
    {
        // The metadata of the endpoint also contains the attributes of the hub.
        var httpContext = hubCallerContext.GetHttpContext();
        var endpointMetadata = httpContext?.GetEndpoint()?.Metadata;
        var isHubEndpoint = endpointMetadata?.GetMetadata<HubMetadata>() != null;
        IReadOnlyList<object> metadata = isHubEndpoint ? endpointMetadata! : hub.GetType().GetCustomAttributes(true);

        // The fallback policy only applies to the endpoints.
        if (metadata.Any(x => x is IAllowAnonymous) ||
            (!isHubEndpoint && !metadata.Any(x => x is IAuthorizeData or IAuthorizationRequirementData)))
        {
            return true;
        }

        return await IsAuthorizedAsync(claimsPrincipal, serviceProvider, metadata, (object?)httpContext ?? fallbackResource);
    }

    private static async Task<bool> IsHubMethodAuthorizedAsync(ClaimsPrincipal claimsPrincipal, HubInvocationContext invocationContext)
    {
        // SignalR ignores IAllowAnonymous here and uses the fallback policy if the method has any attribute.
        var metadata = invocationContext.HubMethod.GetCustomAttributes(true);
        return metadata.Length == 0 ||
               await IsAuthorizedAsync(claimsPrincipal, invocationContext.ServiceProvider, metadata, HubMethodArgumentHelper.WithClientArguments(invocationContext));
    }

    private static async Task<bool> IsAuthorizedAsync(ClaimsPrincipal claimsPrincipal, IServiceProvider serviceProvider, IReadOnlyList<object> metadata, object resource)
    {
        var policy = await AuthorizationPolicy.CombineAsync(serviceProvider.GetRequiredService<IAuthorizationPolicyProvider>(), metadata);
        return policy == null ||
               (await serviceProvider.GetRequiredService<IAuthorizationService>().AuthorizeAsync(claimsPrincipal, resource, policy)).Succeeded;
    }

    protected virtual async Task HandleDynamicClaimsPrincipalAsync(ClaimsPrincipal? claimsPrincipal, IServiceProvider serviceProvider, HubCallerContext hubCallerContext, bool skipCheckDynamicClaimsInterval)
    {
        if (claimsPrincipal?.Identity != null &&
            claimsPrincipal.Identity.IsAuthenticated &&
            serviceProvider.GetRequiredService<IOptions<AbpClaimsPrincipalFactoryOptions>>().Value
                .IsDynamicClaimsEnabled)
        {
            var checkDynamicClaimsInterval = serviceProvider.GetRequiredService<IOptions<AbpSignalROptions>>().Value.CheckDynamicClaimsInterval;
            if (!skipCheckDynamicClaimsInterval &&
                checkDynamicClaimsInterval.HasValue &&
                DynamicClaimsPrincipals.TryGetValue(hubCallerContext, out var current) &&
                Stopwatch.GetElapsedTime(current.StartTimestamp) < checkDynamicClaimsInterval.Value)
            {
                // Dynamic claims are not checked because the interval has not passed yet.
                return;
            }

            var startTimestamp = Stopwatch.GetTimestamp();

            // Clone the identities, since the contributors change them and ClaimsPrincipal.Clone() shares them.
            var dynamicClaimsPrincipal = await serviceProvider.GetRequiredService<IAbpClaimsPrincipalFactory>()
                .CreateDynamicAsync(new ClaimsPrincipal(claimsPrincipal.Identities.Select(x => x.Clone())));
            if (dynamicClaimsPrincipal.Identity?.IsAuthenticated != true)
            {
                // Aborting the connection doesn't stop the current invocation.
                hubCallerContext.Abort();
                throw new HubException("The user of the connection is no longer authenticated.");
            }

            DynamicClaimsPrincipals.AddOrUpdate(hubCallerContext, new DynamicClaimsPrincipal(dynamicClaimsPrincipal, startTimestamp));
        }
    }

    private sealed record DynamicClaimsPrincipal(ClaimsPrincipal ClaimsPrincipal, long StartTimestamp);
}
