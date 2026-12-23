using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.Identity;
using Xunit;

namespace Volo.Abp.OpenIddict.Integration;

public class OpenIddictPasswordGrantExternalLoginLinkExistingUsers_Integration_Tests : OpenIddictPasswordGrantIntegrationTestBase
{
    protected override void ConfigureServices(IServiceCollection services)
    {
        services.Configure<AbpIdentityOptions>(options =>
        {
            options.ExternalLoginProviders.Add<TestExternalLoginProvider>(TestExternalLoginProvider.Name);
            options.AllowExternalLoginProvidersToLinkExistingUsers = true;
        });
    }

    [Fact]
    public async Task External_Login_Should_Sign_In_A_User_That_Is_Not_Linked_When_It_Is_Allowed()
    {
        await WithUnitOfWorkAsync(async serviceProvider =>
        {
            var userManager = serviceProvider.GetRequiredService<IdentityUserManager>();
            var user = await userManager.FindByNameAsync(OpenIddictPasswordGrantTestData.UserName);
            (await userManager.IsLinkedToExternalLoginProviderAsync(user, TestExternalLoginProvider.Name)).ShouldBeFalse();
            (await userManager.SetTwoFactorEnabledAsync(user, false)).CheckErrors();
        });

        var response = await RequestPasswordTokenAsync(password: TestExternalLoginProvider.Password);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("access_token").GetString().ShouldNotBeNullOrWhiteSpace();
    }
}
