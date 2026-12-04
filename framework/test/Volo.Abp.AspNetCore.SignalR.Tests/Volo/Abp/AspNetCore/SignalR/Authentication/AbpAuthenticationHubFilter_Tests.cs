using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Shouldly;
using Volo.Abp.Security.Claims;
using Xunit;

namespace Volo.Abp.AspNetCore.SignalR.Authentication;

public class AbpAuthenticationHubFilter_Tests : AbpAspNetCoreTestBase<Program>
{
    [Fact]
    public async Task Should_Use_The_User_Of_The_Connection_When_The_Connection_Ends()
    {
        var currentPrincipalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(AbpClaimTypes.UserId, "1fcf46b2-28c3-48d0-8bac-fa53268a2775") }, "Test"));

        ClaimsPrincipal? principalWhileDisconnecting = null;
        await ((IHubFilter)new AbpAuthenticationHubFilter()).OnDisconnectedAsync(
            new HubLifetimeContext(new TestHubCallerContext(user), ServiceProvider, new TestHub()),
            null,
            (_, _) =>
            {
                principalWhileDisconnecting = currentPrincipalAccessor.Principal;
                return Task.CompletedTask;
            });

        principalWhileDisconnecting.ShouldBeSameAs(user);
    }

    [Fact]
    public async Task Should_Keep_The_Current_User_When_The_Connection_Ends()
    {
        var currentPrincipalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        var connectionUser = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(AbpClaimTypes.UserId, "1fcf46b2-28c3-48d0-8bac-fa53268a2775") }, "Test"));
        var currentUser = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(AbpClaimTypes.UserId, "8a1c5c6e-0a3e-4e43-9f5c-3b7b6f1f0d21") }, "Test"));

        ClaimsPrincipal? principalWhileDisconnecting = null;
        using (currentPrincipalAccessor.Change(currentUser))
        {
            await ((IHubFilter)new AbpAuthenticationHubFilter()).OnDisconnectedAsync(
                new HubLifetimeContext(new TestHubCallerContext(connectionUser), ServiceProvider, new TestHub()),
                null,
                (_, _) =>
                {
                    principalWhileDisconnecting = currentPrincipalAccessor.Principal;
                    return Task.CompletedTask;
                });
        }

        principalWhileDisconnecting.ShouldBeSameAs(currentUser);
    }

    private class TestHub : Hub
    {
    }

    private class TestHubCallerContext : HubCallerContext
    {
        public TestHubCallerContext(ClaimsPrincipal user)
        {
            User = user;
        }

        public override string ConnectionId => "test-connection";

        public override string? UserIdentifier => null;

        public override ClaimsPrincipal? User { get; }

        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();

        public override IFeatureCollection Features { get; } = new FeatureCollection();

        public override CancellationToken ConnectionAborted => CancellationToken.None;

        public override void Abort()
        {
        }
    }
}
