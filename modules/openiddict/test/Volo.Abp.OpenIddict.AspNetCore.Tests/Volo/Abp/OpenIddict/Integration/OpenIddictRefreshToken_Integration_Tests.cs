using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using Shouldly;
using Volo.Abp.Identity;
using Xunit;

namespace Volo.Abp.OpenIddict.Integration;

public class OpenIddictRefreshToken_Integration_Tests : OpenIddictPasswordGrantIntegrationTestBase
{
    [Fact]
    public async Task Should_Rotate_Refresh_Tokens()
    {
        var refreshToken = await GetRefreshTokenAsync();

        for (var i = 0; i < 3; i++)
        {
            var response = await RequestRefreshTokenAsync(refreshToken);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);

            var newRefreshToken = await ReadRefreshTokenAsync(response);
            newRefreshToken.ShouldNotBe(refreshToken);
            refreshToken = newRefreshToken;
        }
    }

    [Fact]
    public async Task Should_Revoke_The_Authorization_When_A_Redeemed_Refresh_Token_Is_Replayed()
    {
        var replayedToken = await GetRefreshTokenAsync();

        var response = await RequestRefreshTokenAsync(replayedToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var latestToken = await ReadRefreshTokenAsync(response);

        await AssertInvalidGrantAsync(await RequestRefreshTokenAsync(replayedToken));
        await AssertInvalidGrantAsync(await RequestRefreshTokenAsync(latestToken));

        var statuses = await WithUnitOfWorkAsync(async serviceProvider =>
        {
            var authorizationManager = serviceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();
            var result = new List<string>();
            await foreach (var authorization in authorizationManager.ListAsync())
            {
                result.Add(await authorizationManager.GetStatusAsync(authorization));
            }

            return result;
        });

        statuses.ShouldNotBeEmpty();
        statuses.ShouldAllBe(status => status == OpenIddictConstants.Statuses.Revoked);
    }

    private async Task<string> GetRefreshTokenAsync()
    {
        await WithUnitOfWorkAsync(async serviceProvider =>
        {
            var userManager = serviceProvider.GetRequiredService<IdentityUserManager>();
            var user = await userManager.FindByNameAsync(OpenIddictPasswordGrantTestData.UserName);
            (await userManager.SetTwoFactorEnabledAsync(user, false)).CheckErrors();
        });

        var response = await RequestPasswordTokenAsync(new Dictionary<string, string>
        {
            ["scope"] = OpenIddictConstants.Scopes.OfflineAccess
        });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return await ReadRefreshTokenAsync(response);
    }

    private Task<HttpResponseMessage> RequestRefreshTokenAsync(string refreshToken)
    {
        return Client.PostAsync("/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = OpenIddictConstants.GrantTypes.RefreshToken,
            ["client_id"] = "test-client",
            ["client_secret"] = "test-secret",
            ["refresh_token"] = refreshToken
        }));
    }

    private static async Task<string> ReadRefreshTokenAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var refreshToken = document.RootElement.GetProperty("refresh_token").GetString();
        refreshToken.ShouldNotBeNullOrWhiteSpace();
        return refreshToken;
    }
}
