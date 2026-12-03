using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;

namespace Volo.Abp.AspNetCore.SignalR.SampleHubs;

[Authorize]
public class AuthorizedAbpHub : AbpHub
{
}

[Authorize]
public class AuthorizedGenericAbpHub : AbpHub<IAuthorizedGenericAbpHubClient>
{
    public virtual Task<string> GetValueAsync()
    {
        return Task.FromResult("value");
    }
}

public interface IAuthorizedGenericAbpHubClient
{
}

[Authorize]
public class AuthorizedAbpHubWithDisconnectHandler : AbpHub
{
    public bool Disconnected { get; private set; }

    public override async Task OnDisconnectedAsync(System.Exception? exception)
    {
        Disconnected = true;
        await base.OnDisconnectedAsync(exception);
    }
}
