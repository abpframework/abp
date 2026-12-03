using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.AspNetCore.SignalR.SampleHubs;
using Volo.Abp.Authorization;
using Xunit;

namespace Volo.Abp.AspNetCore.SignalR;

public class AbpHubAuthorization_Tests : AbpAspNetCoreTestBase<Program>
{
    [Fact]
    public async Task Should_Not_Check_Authorization_When_The_Connection_Ends()
    {
        var hub = GetRequiredService<AuthorizedAbpHub>();

        await hub.OnDisconnectedAsync(null);
    }

    [Fact]
    public async Task Should_Not_Check_Authorization_When_The_Connection_Of_A_Typed_Hub_Ends()
    {
        var hub = GetRequiredService<AuthorizedGenericAbpHub>();

        await hub.OnDisconnectedAsync(new Exception("The connection was closed."));
    }

    [Fact]
    public async Task Should_Not_Check_Authorization_When_The_Connection_Of_A_Hub_With_Its_Own_Disconnect_Handler_Ends()
    {
        var hub = GetRequiredService<AuthorizedAbpHubWithDisconnectHandler>();

        await hub.OnDisconnectedAsync(null);

        hub.Disconnected.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Still_Check_Authorization_Of_Hub_Methods()
    {
        var hub = GetRequiredService<AuthorizedGenericAbpHub>();

        await Should.ThrowAsync<AbpAuthorizationException>(() => hub.GetValueAsync());
    }
}
