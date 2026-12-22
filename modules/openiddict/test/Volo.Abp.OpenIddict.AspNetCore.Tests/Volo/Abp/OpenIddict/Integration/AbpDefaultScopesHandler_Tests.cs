using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;
using Shouldly;
using Volo.Abp.AspNetCore.TestBase;
using Xunit;

namespace Volo.Abp.OpenIddict.Integration;

public class AbpDefaultScopesHandler_Tests : AbpWebApplicationFactoryIntegratedTest<Program>
{
    protected override void ConfigureServices(IServiceCollection services)
    {
        services.Configure<AbpOpenIddictAspNetCoreOptions>(options => options.UseDefaultScopesForClientCredentials = true);
    }

    [Fact]
    public async Task Should_Add_Default_Scopes_For_Client_Credentials_Token_Request()
    {
        var principal = await HandleAsync(OpenIddictServerEndpointType.Token);

        principal.GetScopes().ShouldContain(OpenIddictConstants.Scopes.OfflineAccess);
    }

    [Theory]
    [InlineData(OpenIddictServerEndpointType.Authorization)]
    [InlineData(OpenIddictServerEndpointType.EndUserVerification)]
    public async Task Should_Not_Add_Default_Scopes_When_Grant_Type_Is_Sent_To_Another_Endpoint(OpenIddictServerEndpointType endpointType)
    {
        var principal = await HandleAsync(endpointType);

        principal.GetScopes().ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Not_Add_Default_Scopes_Without_Server_Transaction()
    {
        var principal = await HandleAsync(endpointType: null);

        principal.GetScopes().ShouldBeEmpty();
    }

    private async Task<ClaimsPrincipal> HandleAsync(OpenIddictServerEndpointType? endpointType)
    {
        using var scope = ServiceProvider.CreateScope();
        var httpContextAccessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        if (endpointType.HasValue)
        {
            httpContext.Features.Set(new OpenIddictServerAspNetCoreFeature
            {
                Transaction = new OpenIddictServerTransaction
                {
                    EndpointType = endpointType.Value,
                    Options = new OpenIddictServerOptions(),
                    Logger = NullLogger.Instance
                }
            });
        }

        var previousHttpContext = httpContextAccessor.HttpContext;
        httpContextAccessor.HttpContext = httpContext;

        try
        {
            var request = new OpenIddictRequest
            {
                GrantType = OpenIddictConstants.GrantTypes.ClientCredentials,
                ClientId = "test-client"
            };
            var principal = new ClaimsPrincipal(new ClaimsIdentity("test"));

            await scope.ServiceProvider.GetRequiredService<AbpDefaultScopesHandler>()
                .HandleAsync(new AbpOpenIddictClaimsPrincipalHandlerContext(scope.ServiceProvider, request, principal));

            return principal;
        }
        finally
        {
            httpContextAccessor.HttpContext = previousHttpContext;
        }
    }
}
