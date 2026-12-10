#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using Shouldly;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.AspNetCore.TestBase;
using Volo.Abp.Modularity;
using Volo.Abp.OpenIddict.Applications;
using Volo.Abp.Uow;
using Xunit;
using IdentityUser = Volo.Abp.Identity.IdentityUser;

namespace Volo.Abp.OpenIddict.Integration;

[DependsOn(typeof(OpenIddictTokenIntegrationTestModule))]
public class AuthorizationEndpointGrantTypeTestModule : AbpModule
{
    public const string CodeClientId = "code-client";
    public const string TokenClientId = "token-client";
    public const string ConfidentialClientId = "confidential-client";
    public const string ConfidentialClientSecret = "confidential-secret";
    public const string RedirectUri = "https://app.test/callback";
    public const string Scope = "grant-type-test";
    public const string UserName = "grant-type-user";
    public const string Password = "1q2w3E*";

    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        PreConfigure<OpenIddictServerBuilder>(builder =>
        {
            builder.AddEventHandler<OpenIddictServerEvents.ProcessSignInContext>(handler =>
                handler.UseInlineHandler(signIn =>
                {
                    GetRecorder(signIn).Scopes[SignInRecorder.GetKey(signIn)] = signIn.Principal!.GetScopes();
                    return default;
                }).SetOrder(OpenIddictServerHandlers.ValidateSignInDemand.Descriptor.Order + 1));

            builder.AddEventHandler<OpenIddictServerEvents.ProcessSignInContext>(handler =>
                handler.UseInlineHandler(signIn =>
                {
                    if (signIn.AccessTokenPrincipal != null)
                    {
                        GetRecorder(signIn).AccessTokenSubjects[SignInRecorder.GetKey(signIn)] =
                            signIn.AccessTokenPrincipal.GetClaim(OpenIddictConstants.Claims.Subject);
                    }

                    return default;
                }).SetOrder(OpenIddictServerHandlers.PrepareAccessTokenPrincipal.Descriptor.Order + 1));
        });
    }

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddSingleton<SignInRecorder>();
        context.Services.GetSingletonInstance<ApplicationPartManager>().ApplicationParts
            .AddIfNotContains(typeof(GrantTypeTestLoginController).Assembly);
        Configure<AbpOpenIddictAspNetCoreOptions>(options =>
        {
            options.UseDefaultScopesForClientCredentials = true;
            options.UseDefaultScopesForPassword = true;
            options.UseDefaultScopesForTokenExchange = true;
        });
    }

    public override async Task OnApplicationInitializationAsync(ApplicationInitializationContext context)
    {
        using var scope = context.ServiceProvider.CreateScope();
        using var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>().Begin();
        var applicationManager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();

        var codeClient = new AbpApplicationDescriptor
        {
            ClientId = CodeClientId,
            ClientType = OpenIddictConstants.ClientTypes.Public,
            ConsentType = OpenIddictConstants.ConsentTypes.Implicit,
            Permissions =
            {
                OpenIddictConstants.Permissions.Endpoints.Authorization,
                OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode,
                OpenIddictConstants.Permissions.ResponseTypes.Code,
                OpenIddictConstants.Permissions.Prefixes.Scope + Scope
            }
        };
        codeClient.RedirectUris.Add(new Uri(RedirectUri));
        await applicationManager.CreateAsync(codeClient);

        // A client that receives access tokens from the authorization endpoint (implicit flow).
        var tokenClient = new AbpApplicationDescriptor
        {
            ClientId = TokenClientId,
            ClientType = OpenIddictConstants.ClientTypes.Public,
            ConsentType = OpenIddictConstants.ConsentTypes.Implicit,
            Permissions =
            {
                OpenIddictConstants.Permissions.Endpoints.Authorization,
                OpenIddictConstants.Permissions.GrantTypes.Implicit,
                OpenIddictConstants.Permissions.ResponseTypes.Token
            }
        };
        tokenClient.RedirectUris.Add(new Uri(RedirectUri));
        await applicationManager.CreateAsync(tokenClient);

        await applicationManager.CreateAsync(new AbpApplicationDescriptor
        {
            ClientId = ConfidentialClientId,
            ClientSecret = ConfidentialClientSecret,
            ClientType = OpenIddictConstants.ClientTypes.Confidential,
            Permissions =
            {
                OpenIddictConstants.Permissions.Endpoints.Token,
                OpenIddictConstants.Permissions.GrantTypes.Password,
                OpenIddictConstants.Permissions.GrantTypes.TokenExchange,
                OpenIddictConstants.Permissions.Prefixes.Scope + Scope
            }
        });

        var users = scope.ServiceProvider.GetRequiredService<Volo.Abp.Identity.IdentityUserManager>();
        (await users.CreateAsync(new IdentityUser(Guid.NewGuid(), UserName, UserName + "@example.test"), Password)).CheckErrors();

        await uow.CompleteAsync();
    }

    private static SignInRecorder GetRecorder(OpenIddictServerEvents.ProcessSignInContext signIn)
    {
        return signIn.Transaction.GetHttpRequest()!.HttpContext.RequestServices.GetRequiredService<SignInRecorder>();
    }
}

[Route("test/grant-type")]
public class GrantTypeTestLoginController : AbpController
{
    [HttpPost("login")]
    public async Task<IActionResult> LoginAsync([FromServices] SignInManager<IdentityUser> signInManager)
    {
        var user = await signInManager.UserManager.FindByNameAsync(AuthorizationEndpointGrantTypeTestModule.UserName);
        await signInManager.SignInAsync(user!, false);
        return Ok();
    }
}

public class SignInRecorder
{
    public ConcurrentDictionary<string, ImmutableArray<string>> Scopes { get; } = new();

    public ConcurrentDictionary<string, string?> AccessTokenSubjects { get; } = new();

    public static string GetKey(OpenIddictServerEndpointType endpointType, string? grantType = null)
    {
        return endpointType + ":" + grantType;
    }

    public static string GetKey(OpenIddictServerEvents.ProcessSignInContext signIn)
    {
        return GetKey(signIn.EndpointType,
            signIn.EndpointType == OpenIddictServerEndpointType.Token ? signIn.Request?.GrantType : null);
    }
}

// The grant_type parameter is only validated by the token endpoint, so an authorization request may contain
// grant_type=client_credentials. It must not change the claims or scopes of the user's tokens.
public class AuthorizationEndpointGrantType_Integration_Tests : AbpAspNetCoreIntegratedTestBase<AuthorizationEndpointGrantTypeTestModule>
{
    private SignInRecorder Recorder => GetRequiredService<SignInRecorder>();

    [Fact]
    public async Task Access_Token_From_Authorization_Endpoint_Should_Keep_The_User_Subject()
    {
        using var response = await AuthorizeAsync(AuthorizationEndpointGrantTypeTestModule.TokenClientId, "token");

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.OriginalString.ShouldContain("access_token=");
        GetRecorded(Recorder.AccessTokenSubjects, OpenIddictServerEndpointType.Authorization).ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task Authorization_Request_Should_Not_Get_Default_Scopes()
    {
        using var response = await AuthorizeAsync(AuthorizationEndpointGrantTypeTestModule.CodeClientId, "code");

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.OriginalString.ShouldContain("code=");
        GetRecorded(Recorder.Scopes, OpenIddictServerEndpointType.Authorization).ShouldBeEmpty();
    }

    [Fact]
    public async Task Client_Credentials_Token_Request_Should_Get_Default_Scopes_Without_Subject()
    {
        using var response = await RequestTokenAsync(new Dictionary<string, string>
        {
            ["grant_type"] = OpenIddictConstants.GrantTypes.ClientCredentials,
            ["client_id"] = "test-client",
            ["client_secret"] = "test-secret"
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        GetRecorded(Recorder.Scopes, OpenIddictServerEndpointType.Token, OpenIddictConstants.GrantTypes.ClientCredentials)
            .ShouldContain(OpenIddictConstants.Scopes.OfflineAccess);
        GetRecorded(Recorder.AccessTokenSubjects, OpenIddictServerEndpointType.Token, OpenIddictConstants.GrantTypes.ClientCredentials)
            .ShouldBeNull();
    }

    [Fact]
    public async Task Password_Token_Request_Should_Get_Default_Scopes()
    {
        await RequestPasswordTokenAsync();

        GetRecorded(Recorder.Scopes, OpenIddictServerEndpointType.Token, OpenIddictConstants.GrantTypes.Password)
            .ShouldContain(AuthorizationEndpointGrantTypeTestModule.Scope);
    }

    [Fact]
    public async Task Token_Exchange_Request_Should_Get_Default_Scopes()
    {
        var subjectToken = await RequestPasswordTokenAsync();

        using var response = await RequestTokenAsync(new Dictionary<string, string>
        {
            ["grant_type"] = OpenIddictConstants.GrantTypes.TokenExchange,
            ["client_id"] = AuthorizationEndpointGrantTypeTestModule.ConfidentialClientId,
            ["client_secret"] = AuthorizationEndpointGrantTypeTestModule.ConfidentialClientSecret,
            ["subject_token"] = subjectToken,
            ["subject_token_type"] = OpenIddictConstants.TokenTypeIdentifiers.AccessToken
        });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        GetRecorded(Recorder.Scopes, OpenIddictServerEndpointType.Token, OpenIddictConstants.GrantTypes.TokenExchange)
            .ShouldContain(AuthorizationEndpointGrantTypeTestModule.Scope);
    }

    private async Task<string> RequestPasswordTokenAsync()
    {
        using var response = await RequestTokenAsync(new Dictionary<string, string>
        {
            ["grant_type"] = OpenIddictConstants.GrantTypes.Password,
            ["client_id"] = AuthorizationEndpointGrantTypeTestModule.ConfidentialClientId,
            ["client_secret"] = AuthorizationEndpointGrantTypeTestModule.ConfidentialClientSecret,
            ["username"] = AuthorizationEndpointGrantTypeTestModule.UserName,
            ["password"] = AuthorizationEndpointGrantTypeTestModule.Password
        });

        var content = await response.Content.ReadAsStringAsync();
        response.StatusCode.ShouldBe(HttpStatusCode.OK, content);
        return JsonDocument.Parse(content).RootElement.GetProperty("access_token").GetString()!;
    }

    private async Task<HttpResponseMessage> RequestTokenAsync(Dictionary<string, string> parameters)
    {
        return await Client.PostAsync("/connect/token", new FormUrlEncodedContent(parameters));
    }

    private async Task<HttpResponseMessage> AuthorizeAsync(string clientId, string responseType)
    {
        using var login = await Client.PostAsync("/test/grant-type/login", null);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cookies = string.Join("; ", login.Headers.GetValues("Set-Cookie").Select(value => value.Split(';')[0]));

        using var request = new HttpRequestMessage(HttpMethod.Get,
            "/connect/authorize?client_id=" + clientId +
            "&response_type=" + responseType +
            "&redirect_uri=" + Uri.EscapeDataString(AuthorizationEndpointGrantTypeTestModule.RedirectUri) +
            "&grant_type=client_credentials");
        request.Headers.Add("Cookie", cookies);
        return await Client.SendAsync(request);
    }

    private static T GetRecorded<T>(ConcurrentDictionary<string, T> values, OpenIddictServerEndpointType endpointType, string? grantType = null)
    {
        var key = SignInRecorder.GetKey(endpointType, grantType);
        values.TryGetValue(key, out var value).ShouldBeTrue("No sign-in was recorded for " + key + ".");
        return value!;
    }
}
