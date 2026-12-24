using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Claims;
using Xunit;

namespace Volo.Abp.AspNetCore.SignalR.Authentication;

public class AbpAuthenticationHubFilter_DynamicClaims_Tests : AbpAspNetCoreTestBase<Program>
{
    private readonly TestDynamicClaims _dynamicClaims = new();

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(_dynamicClaims);
        services.AddTransient<TestDynamicClaimsPrincipalContributor>();
        services.Configure<AbpClaimsPrincipalFactoryOptions>(options =>
        {
            options.IsDynamicClaimsEnabled = true;
            options.DynamicContributors.Clear();
            options.DynamicContributors.Add<TestDynamicClaimsPrincipalContributor>();
        });
    }

    [Fact]
    public async Task Should_Use_The_Dynamic_Claims_In_The_Hub_Method()
    {
        var context = new TestHubCallerContext(CreateUser("admin"));

        (await InvokeAsync(context)).ShouldBe(new[] { "admin" });

        _dynamicClaims.Roles = new[] { "guest" };
        PassCheckInterval(context);

        (await InvokeAsync(context)).ShouldBe(new[] { "guest" });
        GetRoles(context.User).ShouldBe(new[] { "admin" });
    }

    [Fact]
    public async Task Should_Keep_Using_The_Dynamic_Claims_Within_The_Check_Interval()
    {
        var context = new TestHubCallerContext(CreateUser("admin"));
        _dynamicClaims.Roles = new[] { "guest" };

        (await InvokeAsync(context)).ShouldBe(new[] { "guest" });
        (await InvokeAsync(context)).ShouldBe(new[] { "guest" });

        _dynamicClaims.ContributeCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Use_The_Dynamic_Claims_When_The_Connection_Starts()
    {
        var context = new TestHubCallerContext(CreateUser("admin"));
        _dynamicClaims.Roles = new[] { "guest" };

        string[] roles = null;
        await new AbpAuthenticationHubFilter().OnConnectedAsync(
            new HubLifetimeContext(context, ServiceProvider, new TestHub()),
            _ =>
            {
                roles = GetRoles(GetRequiredService<ICurrentPrincipalAccessor>().Principal);
                return Task.CompletedTask;
            });

        roles.ShouldBe(new[] { "guest" });
        (await InvokeAsync(context)).ShouldBe(new[] { "guest" });
        _dynamicClaims.ContributeCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Not_Invoke_The_Hub_When_The_User_Is_No_Longer_Authenticated()
    {
        var context = new TestHubCallerContext(CreateUser("admin"));
        await InvokeAsync(context);

        _dynamicClaims.IsUserDeleted = true;
        PassCheckInterval(context);

        var isInvoked = false;
        await Should.ThrowAsync<HubException>(() => InvokeAsync(context, onInvoke: () => isInvoked = true));
        context.IsAborted.ShouldBeTrue();

        // An invocation that was already waiting is not executed within the interval either.
        await Should.ThrowAsync<HubException>(() => InvokeAsync(context, onInvoke: () => isInvoked = true));
        isInvoked.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Not_Call_OnConnected_When_The_User_Is_No_Longer_Authenticated()
    {
        var context = new TestHubCallerContext(CreateUser("admin"));
        _dynamicClaims.IsUserDeleted = true;

        var isInvoked = false;
        await Should.ThrowAsync<HubException>(() => new AbpAuthenticationHubFilter().OnConnectedAsync(
            new HubLifetimeContext(context, ServiceProvider, new TestHub()),
            _ =>
            {
                isInvoked = true;
                return Task.CompletedTask;
            }));

        isInvoked.ShouldBeFalse();
        context.IsAborted.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Check_The_Authorization_With_The_Dynamic_Claims()
    {
        var context = new TestHubCallerContext(CreateUser("admin"));

        await InvokeAsync(context, new TestHub(), nameof(TestHub.AdminMethod));
        await InvokeAsync(context, new AdminHub(), nameof(AdminHub.Method));

        _dynamicClaims.Roles = new[] { "guest" };
        PassCheckInterval(context);

        await Should.ThrowAsync<HubException>(() => InvokeAsync(context, new TestHub(), nameof(TestHub.AdminMethod)));
        await Should.ThrowAsync<HubException>(() => InvokeAsync(context, new AdminHub(), nameof(AdminHub.Method)));
        await InvokeAsync(context, new AdminHub(), nameof(AdminHub.AnonymousMethod));
        await InvokeAsync(context, new TestHub(), nameof(TestHub.Method));
    }

    [Fact]
    public async Task Should_Not_Use_The_Dynamic_Claims_Of_The_Previous_User()
    {
        var context = new TestHubCallerContext(CreateUser("admin"));
        _dynamicClaims.Roles = new[] { "guest" };
        (await InvokeAsync(context)).ShouldBe(new[] { "guest" });

        context.ChangeUser(CreateUser("admin"));
        _dynamicClaims.Roles = new[] { "manager" };

        (await InvokeAsync(context)).ShouldBe(new[] { "manager" });
    }

    [Fact]
    public async Task Should_Keep_The_Anonymous_User()
    {
        var context = new TestHubCallerContext(new ClaimsPrincipal(new ClaimsIdentity()));

        (await InvokeAsync(context)).ShouldBeEmpty();

        _dynamicClaims.ContributeCount.ShouldBe(0);
        context.IsAborted.ShouldBeFalse();
    }

    private async Task<string[]> InvokeAsync(HubCallerContext context, Hub hub = null, string methodName = nameof(TestHub.Method), Action onInvoke = null)
    {
        hub ??= new TestHub();

        string[] roles = null;
        await new AbpAuthenticationHubFilter().InvokeMethodAsync(
            new HubInvocationContext(context, ServiceProvider, hub, hub.GetType().GetMethod(methodName)!, Array.Empty<object>()),
            _ =>
            {
                onInvoke?.Invoke();
                roles = GetRoles(GetRequiredService<ICurrentPrincipalAccessor>().Principal);
                return ValueTask.FromResult<object>(null);
            });

        return roles;
    }

    private void PassCheckInterval(HubCallerContext context)
    {
        var interval = GetRequiredService<IOptions<AbpSignalROptions>>().Value.CheckDynamicClaimsInterval!.Value;
        context.Items["HandleDynamicClaimsPrincipalAsync"] = DateTime.UtcNow.Subtract(interval * 2);
    }

    private static string[] GetRoles(ClaimsPrincipal principal)
    {
        return principal.FindAll(AbpClaimTypes.Role).Select(x => x.Value).ToArray();
    }

    private static ClaimsPrincipal CreateUser(string role)
    {
        return new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim(AbpClaimTypes.UserId, "1fcf46b2-28c3-48d0-8bac-fa53268a2775"), new Claim(AbpClaimTypes.Role, role) },
            "Test", AbpClaimTypes.UserName, AbpClaimTypes.Role));
    }

    private class TestDynamicClaims
    {
        public string[] Roles { get; set; } = { "admin" };

        public bool IsUserDeleted { get; set; }

        public int ContributeCount { get; set; }
    }

    [DisableConventionalRegistration]
    private class TestDynamicClaimsPrincipalContributor : IAbpDynamicClaimsPrincipalContributor
    {
        private readonly TestDynamicClaims _dynamicClaims;

        public TestDynamicClaimsPrincipalContributor(TestDynamicClaims dynamicClaims)
        {
            _dynamicClaims = dynamicClaims;
        }

        public Task ContributeAsync(AbpClaimsPrincipalContributorContext context)
        {
            _dynamicClaims.ContributeCount++;

            if (_dynamicClaims.IsUserDeleted)
            {
                context.ClaimsPrincipal = new ClaimsPrincipal(new ClaimsIdentity());
                return Task.CompletedTask;
            }

            var identity = context.ClaimsPrincipal.Identities.First();
            identity.RemoveAll(AbpClaimTypes.Role);
            identity.AddClaims(_dynamicClaims.Roles.Select(x => new Claim(AbpClaimTypes.Role, x)));
            return Task.CompletedTask;
        }
    }

    [DisableConventionalRegistration]
    private class TestHub : Hub
    {
        public void Method()
        {
        }

        [Authorize(Roles = "admin")]
        public void AdminMethod()
        {
        }
    }

    [DisableConventionalRegistration]
    [Authorize(Roles = "admin")]
    private class AdminHub : Hub
    {
        public void Method()
        {
        }

        [AllowAnonymous]
        public void AnonymousMethod()
        {
        }
    }

    private class TestHubCallerContext : HubCallerContext
    {
        private ClaimsPrincipal _user;

        public TestHubCallerContext(ClaimsPrincipal user)
        {
            _user = user;
        }

        public bool IsAborted { get; private set; }

        public override string ConnectionId => "test-connection";

        public override string UserIdentifier => null;

        public override ClaimsPrincipal User => _user;

        public override IDictionary<object, object> Items { get; } = new Dictionary<object, object>();

        public override IFeatureCollection Features { get; } = new FeatureCollection();

        public override CancellationToken ConnectionAborted => CancellationToken.None;

        public void ChangeUser(ClaimsPrincipal user)
        {
            _user = user;
        }

        public override void Abort()
        {
            IsAborted = true;
        }
    }
}
