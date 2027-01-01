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

    [Fact]
    public async Task Should_Not_Use_The_Request_Token_When_It_Is_Canceled_While_The_Connection_Ends()
    {
        var cancellationTokenProvider = GetRequiredService<ICancellationTokenProvider>();
        using var requestAborted = new CancellationTokenSource();
        GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestAborted = requestAborted.Token };

        bool? isCanceledWhileDisconnecting = null;
        await new AbpHubContextAccessorHubFilter().OnDisconnectedAsync(
            new HubLifetimeContext(new TestHubCallerContext(), ServiceProvider, new TestHub()),
            null,
            (_, _) =>
            {
                requestAborted.Cancel();
                isCanceledWhileDisconnecting = cancellationTokenProvider.Token.IsCancellationRequested;
                return Task.CompletedTask;
            });

        isCanceledWhileDisconnecting.ShouldBe(false);
    }

    [Fact]
    public async Task Should_Keep_The_Request_Token_When_The_Application_Set_It()
    {
        var cancellationTokenProvider = GetRequiredService<ICancellationTokenProvider>();
        using var requestAborted = new CancellationTokenSource();
        requestAborted.Cancel();
        GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestAborted = requestAborted.Token };

        CancellationToken? tokenWhileDisconnecting = null;
        using (cancellationTokenProvider.Use(requestAborted.Token))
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

        tokenWhileDisconnecting.ShouldBe(requestAborted.Token);
    }

    [Fact]
    public async Task Should_Not_Use_The_Request_Token_When_It_Is_Canceled_While_The_Connection_Starts()
    {
        var cancellationTokenProvider = GetRequiredService<ICancellationTokenProvider>();
        using var requestAborted = new CancellationTokenSource();
        GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestAborted = requestAborted.Token };

        bool? isCanceledWhileConnecting = null;
        await ConnectAsync(() =>
        {
            requestAborted.Cancel();
            isCanceledWhileConnecting = cancellationTokenProvider.Token.IsCancellationRequested;
        });

        isCanceledWhileConnecting.ShouldBe(false);
        cancellationTokenProvider.Token.IsCancellationRequested.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Keep_The_Token_That_The_Application_Set_When_The_Connection_Starts()
    {
        var cancellationTokenProvider = GetRequiredService<ICancellationTokenProvider>();
        using var applicationTimeout = new CancellationTokenSource();

        CancellationToken? tokenWhileConnecting = null;
        using (cancellationTokenProvider.Use(applicationTimeout.Token))
        {
            await ConnectAsync(() => tokenWhileConnecting = cancellationTokenProvider.Token);
        }

        tokenWhileConnecting.ShouldBe(applicationTimeout.Token);
    }

    private Task ConnectAsync(Action onConnected)
    {
        // Through the interface, as SignalR calls the filter.
        IHubFilter filter = new AbpHubContextAccessorHubFilter();
        return filter.OnConnectedAsync(
            new HubLifetimeContext(new TestHubCallerContext(), ServiceProvider, new TestHub()),
            _ =>
            {
                onConnected();
                return Task.CompletedTask;
            });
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
