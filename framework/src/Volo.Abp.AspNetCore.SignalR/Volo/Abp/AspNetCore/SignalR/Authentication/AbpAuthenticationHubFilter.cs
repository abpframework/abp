using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Volo.Abp.Security.Claims;

namespace Volo.Abp.AspNetCore.SignalR.Authentication;

public class AbpAuthenticationHubFilter : IHubFilter
{
    private const string DynamicClaimsPrincipalItemName = "AbpDynamicClaimsPrincipal";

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
        var user = hubCallerContext.User;
        await HandleDynamicClaimsPrincipalAsync(user, serviceProvider, hubCallerContext, skipCheckDynamicClaimsInterval);

        var claimsPrincipal = FindDynamicClaimsPrincipalOrNull(user, hubCallerContext);
        if (claimsPrincipal == null)
        {
            return user;
        }

        if (claimsPrincipal.Identity?.IsAuthenticated != true)
        {
            // Aborting the connection doesn't stop the current invocation.
            throw new HubException("The user of the connection is no longer authenticated.");
        }

        return claimsPrincipal;
    }

    /// <summary>
    /// Checks the authorization attributes of the hub and the hub method with the given principal.
    /// </summary>
    protected virtual async Task CheckAuthorizationAsync(ClaimsPrincipal claimsPrincipal, HubInvocationContext invocationContext)
    {
        var methodAttributes = invocationContext.HubMethod.GetCustomAttributes(true);
        if (methodAttributes.OfType<IAllowAnonymous>().Any())
        {
            return;
        }

        // Use the same resources as the endpoint of the hub and SignalR, since the authorization handlers may depend on them.
        var hubAttributes = invocationContext.Hub.GetType().GetCustomAttributes(true);
        if (!await IsAuthorizedAsync(claimsPrincipal, invocationContext.ServiceProvider, hubAttributes, (object?)invocationContext.Context.GetHttpContext() ?? invocationContext) ||
            !await IsAuthorizedAsync(claimsPrincipal, invocationContext.ServiceProvider, methodAttributes, invocationContext))
        {
            throw new HubException($"Failed to invoke '{invocationContext.HubMethodName}' because user is unauthorized");
        }
    }

    private static async Task<bool> IsAuthorizedAsync(ClaimsPrincipal claimsPrincipal, IServiceProvider serviceProvider, IReadOnlyList<object> attributes, object resource)
    {
        if (!attributes.Any(x => x is IAuthorizeData or IAuthorizationRequirementData))
        {
            return true;
        }

        var policy = await AuthorizationPolicy.CombineAsync(serviceProvider.GetRequiredService<IAuthorizationPolicyProvider>(), attributes);
        return policy == null ||
               (await serviceProvider.GetRequiredService<IAuthorizationService>().AuthorizeAsync(claimsPrincipal, resource, policy)).Succeeded;
    }

    private static ClaimsPrincipal? FindDynamicClaimsPrincipalOrNull(ClaimsPrincipal? user, HubCallerContext hubCallerContext)
    {
        // The user of the connection can be replaced, then the principal created from the previous user is not valid.
        return hubCallerContext.Items.TryGetValue(DynamicClaimsPrincipalItemName, out var item) &&
               item is DynamicClaimsPrincipalItem dynamicClaimsPrincipalItem &&
               ReferenceEquals(dynamicClaimsPrincipalItem.User, user)
            ? dynamicClaimsPrincipalItem.ClaimsPrincipal
            : null;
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
                FindDynamicClaimsPrincipalOrNull(claimsPrincipal, hubCallerContext) != null &&
                hubCallerContext.Items.TryGetValue(nameof(HandleDynamicClaimsPrincipalAsync), out var lastCheckDynamicClaimsTime) &&
                lastCheckDynamicClaimsTime is DateTime lastCheckDynamicClaimsTimeValue)
            {
                if (DateTime.UtcNow.Subtract(lastCheckDynamicClaimsTimeValue) < checkDynamicClaimsInterval.Value)
                {
                    // Dynamic claims are not checked because the interval has not passed yet.
                    return;
                }
            }

            // Clone the identities, since the contributors change them and ClaimsPrincipal.Clone() shares them.
            var dynamicClaimsPrincipal = await serviceProvider.GetRequiredService<IAbpClaimsPrincipalFactory>()
                .CreateDynamicAsync(new ClaimsPrincipal(claimsPrincipal.Identities.Select(x => x.Clone())));

            hubCallerContext.Items[DynamicClaimsPrincipalItemName] = new DynamicClaimsPrincipalItem(claimsPrincipal, dynamicClaimsPrincipal);
            hubCallerContext.Items[nameof(HandleDynamicClaimsPrincipalAsync)] = DateTime.UtcNow;

            if (dynamicClaimsPrincipal.Identity?.IsAuthenticated != true)
            {
                hubCallerContext.Abort();
            }
        }
    }

    private sealed record DynamicClaimsPrincipalItem(ClaimsPrincipal User, ClaimsPrincipal ClaimsPrincipal);
}
