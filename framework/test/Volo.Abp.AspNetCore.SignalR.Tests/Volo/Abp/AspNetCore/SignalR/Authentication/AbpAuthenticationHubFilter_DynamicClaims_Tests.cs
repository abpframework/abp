using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Security.Principal;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Claims;
using Xunit;

namespace Volo.Abp.AspNetCore.SignalR.Authentication;

[Collection("AbpAspNetCoreSignalR")]
public class AbpAuthenticationHubFilter_DynamicClaims_Tests : AbpAspNetCoreTestBase<Program>
{
    private readonly TestDynamicClaims _dynamicClaims = new();
    private readonly TestAuthorizationHandler _authorizationHandler = new();

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(_dynamicClaims);
        services.AddTransient<TestDynamicClaimsPrincipalContributor>();
        services.AddSingleton<IAuthorizationHandler>(_authorizationHandler);
        services.AddKeyedSingleton("test", new TestService());
        services.Configure<AuthorizationOptions>(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireRole("admin").Build();
            options.AddPolicy("TestPolicy", policy => policy.AddRequirements(new TestRequirement()));
        });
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
        PassCheckInterval();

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
        PassCheckInterval();

        var isInvoked = false;
        await Should.ThrowAsync<HubException>(() => InvokeAsync(context, onInvoke: () => isInvoked = true));
        context.IsAborted.ShouldBeTrue();

        // An invocation that was already waiting is not executed either.
        PassCheckInterval();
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
        PassCheckInterval();

        await Should.ThrowAsync<HubException>(() => InvokeAsync(context, new TestHub(), nameof(TestHub.AdminMethod)));
        await Should.ThrowAsync<HubException>(() => InvokeAsync(context, new AdminHub(), nameof(AdminHub.Method)));
        await Should.ThrowAsync<HubException>(() => InvokeAsync(context, new AdminHub(), nameof(AdminHub.AnonymousMethod)));
        await InvokeAsync(context, new TestHub(), nameof(TestHub.Method));
    }

    [Fact]
    public async Task Should_Check_The_Authorization_Of_The_Hub_Endpoint_With_The_Dynamic_Claims()
    {
        var policy = new AuthorizationPolicyBuilder().RequireRole("admin").Build();
        foreach (var metadata in new object[] { new AuthorizeAttribute { Roles = "admin" }, policy })
        {
            _dynamicClaims.Roles = new[] { "admin" };
            var context = new TestHubCallerContext(CreateUser("admin"));
            context.SetEndpoint(new HubMetadata(typeof(TestHub)), metadata);

            await InvokeAsync(context);

            _dynamicClaims.Roles = new[] { "guest" };
            PassCheckInterval();

            await Should.ThrowAsync<HubException>(() => InvokeAsync(context));
        }
    }

    [Fact]
    public async Task Should_Check_The_Fallback_Policy_Of_The_Hub_Endpoint_With_The_Dynamic_Claims()
    {
        var context = new TestHubCallerContext(CreateUser("admin"));
        context.SetEndpoint(new HubMetadata(typeof(TestHub)));

        await InvokeAsync(context);

        _dynamicClaims.Roles = new[] { "guest" };
        PassCheckInterval();

        await Should.ThrowAsync<HubException>(() => InvokeAsync(context));
    }

    [Fact]
    public async Task Should_Check_The_Authorization_Of_The_Hub_Endpoint_When_The_Connection_Starts()
    {
        var context = new TestHubCallerContext(CreateUser("admin"));
        context.SetEndpoint(new HubMetadata(typeof(TestHub)), new AuthorizeAttribute { Roles = "admin" });
        _dynamicClaims.Roles = new[] { "guest" };

        var isInvoked = false;
        await Should.ThrowAsync<HubException>(() => new AbpAuthenticationHubFilter().OnConnectedAsync(
            new HubLifetimeContext(context, ServiceProvider, new TestHub()),
            _ =>
            {
                isInvoked = true;
                return Task.CompletedTask;
            }));

        isInvoked.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Keep_The_Dynamic_Claims_When_A_Refresh_Of_The_Previous_User_Ends_Later()
    {
        var previousContext = new TestHubCallerContext(CreateUser("admin"));
        var context = new TestHubCallerContext(CreateUser("admin"), previousContext.Items);

        var previousRefresh = new TaskCompletionSource();
        _dynamicClaims.Wait = previousRefresh.Task;
        var previousInvocation = InvokeAsync(previousContext);

        _dynamicClaims.Wait = Task.CompletedTask;
        _dynamicClaims.Roles = new[] { "guest" };
        (await InvokeAsync(context)).ShouldBe(new[] { "guest" });

        previousRefresh.SetResult();
        await previousInvocation;
        (await InvokeAsync(context)).ShouldBe(new[] { "guest" });
        _dynamicClaims.ContributeCount.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Check_The_Authorization_Of_The_Hub_Method_Like_SignalR()
    {
        var context = new TestHubCallerContext(CreateUser("admin"));
        context.SetEndpoint(new HubMetadata(typeof(TestHub)), new AllowAnonymousAttribute());

        await InvokeAsync(context, new TestHub(), nameof(TestHub.AdminMethodWithAllowAnonymous));
        await InvokeAsync(context, new TestHub(), nameof(TestHub.MethodWithAttribute));

        _dynamicClaims.Roles = new[] { "guest" };
        PassCheckInterval();

        await Should.ThrowAsync<HubException>(() => InvokeAsync(context, new TestHub(), nameof(TestHub.AdminMethodWithAllowAnonymous)));
        await Should.ThrowAsync<HubException>(() => InvokeAsync(context, new TestHub(), nameof(TestHub.MethodWithAttribute)));
        await InvokeAsync(context, new TestHub(), nameof(TestHub.Method));
    }

    [Fact]
    public async Task Should_Not_Check_The_Authorization_Of_The_Hub_When_The_Endpoint_Allows_Anonymous()
    {
        var context = new TestHubCallerContext(CreateUser("admin"));
        context.SetEndpoint(new HubMetadata(typeof(AdminHub)), new AuthorizeAttribute { Roles = "admin" }, new AllowAnonymousAttribute());
        _dynamicClaims.Roles = new[] { "guest" };

        await InvokeAsync(context, new AdminHub(), nameof(AdminHub.Method));
        await Should.ThrowAsync<HubException>(() => InvokeAsync(context, new TestHub(), nameof(TestHub.AdminMethod)));
    }

    [Fact]
    public async Task Should_Not_Use_The_Dynamic_Claims_Of_The_Previous_User()
    {
        var context = new TestHubCallerContext(CreateUser("admin"));
        _dynamicClaims.Roles = new[] { "guest" };
        (await InvokeAsync(context)).ShouldBe(new[] { "guest" });

        // SignalR creates a new context with the same items when the user of the connection is replaced.
        var newContext = new TestHubCallerContext(CreateUser("admin"), context.Items);
        _dynamicClaims.Roles = new[] { "manager" };

        (await InvokeAsync(newContext)).ShouldBe(new[] { "manager" });
    }

    [Fact]
    public async Task Should_Not_Share_The_Dynamic_Claims_Between_The_Connections_Of_The_Same_User()
    {
        var user = CreateUser("admin");
        var context = new TestHubCallerContext(user);
        var otherContext = new TestHubCallerContext(user);

        (await InvokeAsync(context)).ShouldBe(new[] { "admin" });

        _dynamicClaims.Roles = new[] { "guest" };
        (await InvokeAsync(otherContext)).ShouldBe(new[] { "guest" });

        (await InvokeAsync(context)).ShouldBe(new[] { "admin" });
        _dynamicClaims.ContributeCount.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Check_The_Authorization_Of_The_Hub_Method_With_The_Client_Arguments()
    {
        var context = new TestHubCallerContext(CreateUser("admin"));
        var service = new TestService();

        await InvokeAsync(context, new TestHub(), nameof(TestHub.MethodWithServerArguments), arguments: new object[]
        {
            "a", CancellationToken.None, Channel.CreateUnbounded<int>().Reader, null, service, service, 42
        });

        _authorizationHandler.Arguments.ShouldBe(new object[] { "a", 42 });
    }

    [Fact]
    public async Task Should_Keep_The_Anonymous_User()
    {
        var context = new TestHubCallerContext(new ClaimsPrincipal(new ClaimsIdentity()));

        (await InvokeAsync(context)).ShouldBeEmpty();

        _dynamicClaims.ContributeCount.ShouldBe(0);
        context.IsAborted.ShouldBeFalse();
    }

    private async Task<string[]> InvokeAsync(HubCallerContext context, Hub hub = null, string methodName = nameof(TestHub.Method), Action onInvoke = null, object[] arguments = null)
    {
        hub ??= new TestHub();

        string[] roles = null;
        try
        {
            await new AbpAuthenticationHubFilter().InvokeMethodAsync(
                new HubInvocationContext(context, ServiceProvider, hub, hub.GetType().GetMethod(methodName)!, arguments ?? Array.Empty<object>()),
                _ =>
                {
                    onInvoke?.Invoke();
                    roles = GetRoles(GetRequiredService<ICurrentPrincipalAccessor>().Principal);
                    return ValueTask.FromResult<object>(null);
                });
        }
        finally
        {
            SetCheckInterval(TimeSpan.FromMinutes(1));
        }

        return roles;
    }

    private void PassCheckInterval()
    {
        // The next invocation refreshes the dynamic claims, InvokeAsync restores the interval.
        SetCheckInterval(TimeSpan.Zero);
    }

    private void SetCheckInterval(TimeSpan interval)
    {
        GetRequiredService<IOptions<AbpSignalROptions>>().Value.CheckDynamicClaimsInterval = interval;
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

        public Task Wait { get; set; } = Task.CompletedTask;
    }

    [DisableConventionalRegistration]
    private class TestDynamicClaimsPrincipalContributor : IAbpDynamicClaimsPrincipalContributor
    {
        private readonly TestDynamicClaims _dynamicClaims;

        public TestDynamicClaimsPrincipalContributor(TestDynamicClaims dynamicClaims)
        {
            _dynamicClaims = dynamicClaims;
        }

        public async Task ContributeAsync(AbpClaimsPrincipalContributorContext context)
        {
            _dynamicClaims.ContributeCount++;
            var roles = _dynamicClaims.Roles;
            await _dynamicClaims.Wait;

            if (_dynamicClaims.IsUserDeleted)
            {
                context.ClaimsPrincipal = new ClaimsPrincipal(new ClaimsIdentity());
                return;
            }

            var identity = context.ClaimsPrincipal.Identities.First();
            identity.RemoveAll(AbpClaimTypes.Role);
            identity.AddClaims(roles.Select(x => new Claim(AbpClaimTypes.Role, x)));
        }
    }

    private class TestRequirement : IAuthorizationRequirement
    {
    }

    private class TestAuthorizationHandler : AuthorizationHandler<TestRequirement, HubInvocationContext>
    {
        public object[] Arguments { get; private set; }

        protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, TestRequirement requirement, HubInvocationContext resource)
        {
            Arguments = resource.HubMethodArguments.ToArray();
            context.Succeed(requirement);
            return Task.CompletedTask;
        }
    }

    private class TestService
    {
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

        [Authorize(Roles = "admin")]
        [AllowAnonymous]
        public void AdminMethodWithAllowAnonymous()
        {
        }

        [HubMethodName("test")]
        public void MethodWithAttribute()
        {
        }

        [Authorize("TestPolicy")]
        public void MethodWithServerArguments(
            string text,
            CancellationToken cancellationToken,
            ChannelReader<int> channel,
            IAsyncEnumerable<int> stream,
            [FromServices] TestService service,
            [FromKeyedServices("test")] TestService keyedService,
            int number)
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
        private readonly ClaimsPrincipal _user;

        public TestHubCallerContext(ClaimsPrincipal user, IDictionary<object, object> items = null)
        {
            _user = user;
            Items = items ?? new Dictionary<object, object>();
        }

        public bool IsAborted { get; private set; }

        public override string ConnectionId => "test-connection";

        public override string UserIdentifier => null;

        public override ClaimsPrincipal User => _user;

        public override IDictionary<object, object> Items { get; }

        public override IFeatureCollection Features { get; } = new FeatureCollection();

        public override CancellationToken ConnectionAborted => CancellationToken.None;

        public void SetEndpoint(params object[] metadata)
        {
            var httpContext = new DefaultHttpContext();
            httpContext.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(metadata), null));
            Features.Set<IHttpContextFeature>(new TestHttpContextFeature { HttpContext = httpContext });
        }

        public override void Abort()
        {
            IsAborted = true;
        }
    }

    private class TestHttpContextFeature : IHttpContextFeature
    {
        public HttpContext HttpContext { get; set; }
    }
}
