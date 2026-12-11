using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using Shouldly;
using Xunit;

namespace Volo.Abp.OpenIddict;

public class RemoveClaimsFromClientCredentialsGrantType_Tests
{
    [Fact]
    public async Task Should_Remove_User_Claims_For_Client_Credentials_Token_Request()
    {
        var context = CreateContext(OpenIddictServerEndpointType.Token, OpenIddictConstants.GrantTypes.ClientCredentials);

        await new RemoveClaimsFromClientCredentialsGrantType().HandleAsync(context);

        context.Principal!.FindFirst(OpenIddictConstants.Claims.Subject).ShouldBeNull();
        context.Principal.FindFirst(OpenIddictConstants.Claims.PreferredUsername).ShouldBeNull();
    }

    [Theory]
    [InlineData(OpenIddictServerEndpointType.Authorization)]
    [InlineData(OpenIddictServerEndpointType.EndUserVerification)]
    public async Task Should_Keep_User_Claims_When_Grant_Type_Is_Sent_To_Another_Endpoint(OpenIddictServerEndpointType endpointType)
    {
        var context = CreateContext(endpointType, OpenIddictConstants.GrantTypes.ClientCredentials);

        await new RemoveClaimsFromClientCredentialsGrantType().HandleAsync(context);

        context.Principal!.FindFirst(OpenIddictConstants.Claims.Subject)!.Value.ShouldBe("user-1");
        context.Principal.FindFirst(OpenIddictConstants.Claims.PreferredUsername)!.Value.ShouldBe("john");
    }

    [Fact]
    public async Task Should_Keep_User_Claims_For_Other_Token_Requests()
    {
        var context = CreateContext(OpenIddictServerEndpointType.Token, OpenIddictConstants.GrantTypes.AuthorizationCode);

        await new RemoveClaimsFromClientCredentialsGrantType().HandleAsync(context);

        context.Principal!.FindFirst(OpenIddictConstants.Claims.Subject)!.Value.ShouldBe("user-1");
    }

    private static OpenIddictServerEvents.ProcessSignInContext CreateContext(OpenIddictServerEndpointType endpointType, string grantType)
    {
        var transaction = new OpenIddictServerTransaction
        {
            EndpointType = endpointType,
            Request = new OpenIddictRequest { GrantType = grantType },
            Options = new OpenIddictServerOptions(),
            Logger = NullLogger.Instance
        };

        return new OpenIddictServerEvents.ProcessSignInContext(transaction)
        {
            Principal = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(OpenIddictConstants.Claims.Subject, "user-1"),
                new Claim(OpenIddictConstants.Claims.PreferredUsername, "john")
            }, "test"))
        };
    }
}
