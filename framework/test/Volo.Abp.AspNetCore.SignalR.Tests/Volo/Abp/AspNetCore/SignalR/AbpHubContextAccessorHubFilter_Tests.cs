using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Shouldly;
using Volo.Abp.Threading;
using Xunit;

namespace Volo.Abp.AspNetCore.SignalR;

public class AbpHubContextAccessorHubFilter_Tests : AbpAspNetCoreTestBase<Program>
{
    [Fact]
    public async Task Should_Not_Use_The_Canceled_Request_Token_When_The_Connection_Ends()
    {
        var cancellationTokenProvider = GetRequiredService<ICancellationTokenProvider>();
        using var requestAborted = new CancellationTokenSource();
        requestAborted.Cancel();
        GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestAborted = requestAborted.Token };

        cancellationTokenProvider.Token.IsCancellationRequested.ShouldBeTrue();

        bool? isCanceledWhileDisconnecting = null;
        await new AbpHubContextAccessorHubFilter().OnDisconnectedAsync(
            new HubLifetimeContext(new TestHubCallerContext(), ServiceProvider, new TestHub()),
            null,
            (_, _) =>
            {
                isCanceledWhileDisconnecting = cancellationTokenProvider.Token.IsCancellationRequested;
                return Task.CompletedTask;
            });

        isCanceledWhileDisconnecting.ShouldBe(false);
        cancellationTokenProvider.Token.IsCancellationRequested.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Keep_The_Token_That_The_Application_Set_When_The_Connection_Ends()
    {
        var cancellationTokenProvider = GetRequiredService<ICancellationTokenProvider>();
        using var requestAborted = new CancellationTokenSource();
        requestAborted.Cancel();
        GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestAborted = requestAborted.Token };
        using var applicationTimeout = new CancellationTokenSource();

        CancellationToken? tokenWhileDisconnecting = null;
        using (cancellationTokenProvider.Use(applicationTimeout.Token))
        {
            await new AbpHubContextAccessorHubFilter().OnDisconnectedAsync(
                new HubLifetimeContext(new TestHubCallerContext(), ServiceProvider, new TestHub()),
                null,
                (_, _) =>
                {
                    tokenWhileDisconnecting = cancellationTokenProvider.Token;
                    return Task.CompletedTask;
                });
        }

        tokenWhileDisconnecting.ShouldBe(applicationTimeout.Token);
    }

    private class TestHub : Hub
    {
    }

    private class TestHubCallerContext : HubCallerContext
    {
        public override string ConnectionId => "test-connection";

        public override string? UserIdentifier => null;

        public override ClaimsPrincipal? User => null;

        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();

        public override IFeatureCollection Features { get; } = new FeatureCollection();

        public override CancellationToken ConnectionAborted => CancellationToken.None;

        public override void Abort()
        {
        }
    }
}
