using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Duende.IdentityModel;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using Xunit;

namespace Volo.Abp.IdentityModel;

public class IdentityModelAuthenticationService_Tests : AbpIdentityModelTestBase
{
    private readonly FakeAuthServerHandler _authServer = new();
    private readonly RecordingDistributedCache _cache = new();
    private readonly IIdentityModelAuthenticationService _authenticationService;

    public IdentityModelAuthenticationService_Tests()
    {
        _authenticationService = GetRequiredService<IIdentityModelAuthenticationService>();
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.AddHttpClient(IdentityModelAuthenticationService.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => _authServer);
        services.Replace(ServiceDescriptor.Singleton<IDistributedCache>(_cache));
    }

    [Theory]
    [InlineData("3600", 1800)]
    [InlineData("1830", 1800)]
    [InlineData("1800", 1770)]
    [InlineData("300", 270)]
    [InlineData("150", 120)]
    [InlineData("20", 16)]
    [InlineData("1", 0.8)]
    public async Task Should_Not_Cache_Token_Longer_Than_Its_Lifetime(string expiresIn, double expectedSeconds)
    {
        _authServer.ExpiresIn = expiresIn;

        await _authenticationService.GetAccessTokenAsync(CreateConfiguration());

        GetTokenCacheExpiration().ShouldBe(TimeSpan.FromSeconds(expectedSeconds));
    }

    [Theory]
    [InlineData(OidcConstants.GrantTypes.ClientCredentials)]
    [InlineData(OidcConstants.GrantTypes.Password)]
    public async Task Should_Use_Token_Lifetime_For_Grant_Type(string grantType)
    {
        _authServer.ExpiresIn = "300";

        await _authenticationService.GetAccessTokenAsync(CreateConfiguration(grantType: grantType));

        GetTokenCacheExpiration().ShouldBe(TimeSpan.FromSeconds(270));
    }

    [Fact]
    public async Task Should_Use_Configured_Expiration_When_It_Is_Shorter_Than_Token_Lifetime()
    {
        _authServer.ExpiresIn = "3600";

        await _authenticationService.GetAccessTokenAsync(CreateConfiguration(cacheAbsoluteExpiration: 60));

        GetTokenCacheExpiration().ShouldBe(TimeSpan.FromSeconds(60));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("null")]
    public async Task Should_Use_Configured_Expiration_When_Token_Lifetime_Is_Missing(string expiresIn)
    {
        _authServer.ExpiresIn = expiresIn;

        await _authenticationService.GetAccessTokenAsync(CreateConfiguration());

        GetTokenCacheExpiration().ShouldBe(TimeSpan.FromSeconds(1800));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("\"invalid\"")]
    [InlineData("99999999999")]
    public async Task Should_Not_Cache_Token_When_Token_Lifetime_Is_Not_Valid(string expiresIn)
    {
        _authServer.ExpiresIn = expiresIn;
        var configuration = CreateConfiguration();

        (await _authenticationService.GetAccessTokenAsync(configuration)).ShouldBe("token-1");
        (await _authenticationService.GetAccessTokenAsync(configuration)).ShouldBe("token-2");

        _cache.Expirations.Keys.ShouldNotContain(x => x.Contains(TokenCacheName));
    }

    [Theory]
    [InlineData("3600", 5)]
    [InlineData("2", 1.6)]
    public async Task Should_Respect_Token_Lifetime_In_Development(string expiresIn, double expectedSeconds)
    {
        GetRequiredService<IAbpHostEnvironment>().EnvironmentName = "Development";
        _authServer.ExpiresIn = expiresIn;

        await _authenticationService.GetAccessTokenAsync(CreateConfiguration());

        GetTokenCacheExpiration().ShouldBe(TimeSpan.FromSeconds(expectedSeconds));
    }

    [Fact]
    public async Task Should_Reuse_Cached_Token()
    {
        _authServer.ExpiresIn = "300";
        var configuration = CreateConfiguration();

        (await _authenticationService.GetAccessTokenAsync(configuration)).ShouldBe("token-1");
        (await _authenticationService.GetAccessTokenAsync(configuration)).ShouldBe("token-1");

        _authServer.TokenRequestCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Not_Change_Discovery_Document_Cache_Expiration()
    {
        _authServer.ExpiresIn = "20";

        await _authenticationService.GetAccessTokenAsync(CreateConfiguration());

        _cache.Expirations.Single(x => x.Key.Contains("IdentityModelDiscoveryDocument")).Value
            .ShouldBe(TimeSpan.FromSeconds(1800));
    }

    private const string TokenCacheName = "IdentityModelToken";

    private TimeSpan? GetTokenCacheExpiration()
    {
        return _cache.Expirations.Single(x => x.Key.Contains(TokenCacheName)).Value;
    }

    private static IdentityClientConfiguration CreateConfiguration(
        string grantType = OidcConstants.GrantTypes.ClientCredentials,
        int cacheAbsoluteExpiration = 1800)
    {
        return new IdentityClientConfiguration(
            FakeAuthServerHandler.Authority,
            "Test_Scope",
            "Test_App",
            "1q2w3e*",
            grantType,
            "admin",
            "1q2w3E*",
            cacheAbsoluteExpiration: cacheAbsoluteExpiration);
    }

    private class FakeAuthServerHandler : HttpMessageHandler
    {
        public const string Authority = "https://localhost:44395";

        public string ExpiresIn { get; set; }

        public int TokenRequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = request,
                Content = new StringContent(GetResponse(request.RequestUri!.AbsolutePath), Encoding.UTF8, "application/json")
            });
        }

        private string GetResponse(string path)
        {
            switch (path)
            {
                case "/.well-known/openid-configuration":
                    return $$"""{"issuer":"{{Authority}}","token_endpoint":"{{Authority}}/connect/token","jwks_uri":"{{Authority}}/.well-known/jwks"}""";
                case "/.well-known/jwks":
                    return """{"keys":[]}""";
                default:
                    TokenRequestCount++;
                    var expiresIn = ExpiresIn == null ? "" : $",\"expires_in\":{ExpiresIn}";
                    return $$"""{"access_token":"token-{{TokenRequestCount}}","token_type":"Bearer"{{expiresIn}}}""";
            }
        }
    }

    private class RecordingDistributedCache : MemoryDistributedCache, IDistributedCache
    {
        public Dictionary<string, TimeSpan?> Expirations { get; } = new();

        public RecordingDistributedCache()
            : base(Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions()))
        {
        }

        Task IDistributedCache.SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token)
        {
            Expirations[key] = options.AbsoluteExpirationRelativeToNow;
            return SetAsync(key, value, options, token);
        }
    }
}
