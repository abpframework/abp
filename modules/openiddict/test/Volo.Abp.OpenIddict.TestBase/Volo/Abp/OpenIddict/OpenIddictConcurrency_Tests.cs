using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using OpenIddict.Abstractions;
using Shouldly;
using Volo.Abp.Caching;
using Volo.Abp.Modularity;
using Volo.Abp.OpenIddict.Authorizations;
using Volo.Abp.OpenIddict.Tokens;
using Volo.Abp.Uow;
using Xunit;

namespace Volo.Abp.OpenIddict;

public abstract class OpenIddictConcurrency_Tests<TStartupModule> : OpenIddictTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly IOpenIddictAuthorizationManager _authorizationManager;
    private readonly IOpenIddictTokenRepository _tokenRepository;
    private readonly IDistributedCache<OpenIddictTokenModel> _tokenCache;
    private readonly AbpOpenIddictTestData _testData;

    protected OpenIddictConcurrency_Tests()
    {
        _authorizationManager = GetRequiredService<IOpenIddictAuthorizationManager>();
        _tokenRepository = GetRequiredService<IOpenIddictTokenRepository>();
        _tokenCache = GetRequiredService<IDistributedCache<OpenIddictTokenModel>>();
        _testData = GetRequiredService<AbpOpenIddictTestData>();
    }

    [Fact]
    public async Task Should_Not_Redeem_A_Token_Twice_With_Stale_Copies()
    {
        var id = await CreateTokenAsync();

        var first = await FindTokenAsync(id);
        var second = await FindTokenAsync(id);

        (await InRequestAsync(manager => manager.TryRedeemAsync(first).AsTask())).ShouldBeTrue();
        (await InRequestAsync(manager => manager.TryRedeemAsync(second).AsTask())).ShouldBeFalse();

        (await GetTokenStatusAsync(id)).ShouldBe(OpenIddictConstants.Statuses.Redeemed);
    }

    [Fact]
    public async Task Should_Not_Redeem_A_Stale_Token_After_Bulk_Revoke()
    {
        var id = await CreateTokenAsync();
        var stale = await FindTokenAsync(id);

        (await InRequestAsync(manager => manager.RevokeByAuthorizationIdAsync(_testData.Authorization2Id.ToString()).AsTask())).ShouldBe(1);

        (await InRequestAsync(manager => manager.TryRedeemAsync(stale).AsTask())).ShouldBeFalse();

        (await GetTokenStatusAsync(id)).ShouldBe(OpenIddictConstants.Statuses.Revoked);
    }

    [Fact]
    public async Task Should_Not_Redeem_A_Token_Redeemed_By_Another_Request_Since_It_Was_Validated()
    {
        var id = await CreateTokenAsync();

        using (var scope = ServiceProvider.CreateScope())
        {
            var tokenManager = scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>();

            // The token endpoint validates the token, then reads it again to redeem it.
            (await WithUnitOfWorkAsync(() => tokenManager.FindByIdAsync(id).AsTask())).ShouldNotBeNull();

            (await InRequestAsync(async manager => await manager.TryRedeemAsync(await manager.FindByIdAsync(id)))).ShouldBeTrue();

            (await WithUnitOfWorkAsync(async () =>
                await tokenManager.TryRedeemAsync(await tokenManager.FindByIdAsync(id)))).ShouldBeFalse();
        }
    }

    [Fact]
    public async Task Should_Update_A_Token_Again_In_The_Same_Request()
    {
        var id = await CreateTokenAsync();

        var status = await InRequestAsync(async manager =>
        {
            (await manager.TryRedeemAsync(await manager.FindByIdAsync(id))).ShouldBeTrue();
            (await manager.TryRevokeAsync(await manager.FindByIdAsync(id))).ShouldBeTrue();
            return await manager.GetStatusAsync(await manager.FindByIdAsync(id));
        });

        status.ShouldBe(OpenIddictConstants.Statuses.Revoked);
        (await GetTokenStatusAsync(id)).ShouldBe(OpenIddictConstants.Statuses.Revoked);
    }

    [Fact]
    public async Task Should_Not_Update_A_Token_Copy_Read_Before_An_Update_In_The_Same_Request()
    {
        var id = await CreateTokenAsync();

        var revoked = await InRequestAsync(async manager =>
        {
            var copyReadBeforeTheUpdate = await manager.FindByIdAsync(id);
            (await manager.TryRedeemAsync(await manager.FindByIdAsync(id))).ShouldBeTrue();
            return await manager.TryRevokeAsync(copyReadBeforeTheUpdate);
        });

        revoked.ShouldBeFalse();
        (await GetTokenStatusAsync(id)).ShouldBe(OpenIddictConstants.Statuses.Redeemed);
    }

    [Fact]
    public async Task Should_Update_A_Token_Read_Again_After_Another_Request_Updated_It()
    {
        var id = await CreateTokenAsync();

        using (var scope = ServiceProvider.CreateScope())
        {
            var tokenManager = scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>();
            (await WithUnitOfWorkAsync(() => tokenManager.FindByIdAsync(id).AsTask())).ShouldNotBeNull();

            (await InRequestAsync(async manager => await manager.TryRedeemAsync(await manager.FindByIdAsync(id)))).ShouldBeTrue();

            (await WithUnitOfWorkAsync(async () =>
                await tokenManager.TryRevokeAsync(await tokenManager.FindByIdAsync(id)))).ShouldBeTrue();
        }

        (await GetTokenStatusAsync(id)).ShouldBe(OpenIddictConstants.Statuses.Revoked);
    }

    [Fact]
    public async Task Should_Remove_The_Cached_Token_Query_When_A_Token_Is_Updated()
    {
        var id = await CreateTokenAsync();
        var subject = CreateTokenDescriptor().Subject;

        Task<string[]> GetTokenStatusesAsync() => InRequestAsync(async manager =>
        {
            var statuses = new List<string>();
            await foreach (var token in manager.FindBySubjectAsync(subject))
            {
                statuses.Add(await manager.GetStatusAsync(token));
            }
            return statuses.ToArray();
        });

        (await GetTokenStatusesAsync()).ShouldBe(new[] { OpenIddictConstants.Statuses.Valid });

        (await InRequestAsync(async manager => await manager.TryRedeemAsync(await manager.FindByIdAsync(id)))).ShouldBeTrue();

        (await GetTokenStatusesAsync()).ShouldBe(new[] { OpenIddictConstants.Statuses.Redeemed });
    }

    [Fact]
    public async Task Should_Read_The_Stored_Token_In_The_Same_Unit_Of_Work_After_A_Failed_Redeem()
    {
        var id = await CreateTokenAsync();
        var stale = await FindTokenAsync(id);

        await InRequestAsync(manager => manager.RevokeByAuthorizationIdAsync(_testData.Authorization2Id.ToString()).AsTask());

        var status = await InRequestAsync(async manager =>
        {
            (await manager.TryRedeemAsync(stale)).ShouldBeFalse();
            return await manager.GetStatusAsync(await manager.FindByIdAsync(id));
        });

        status.ShouldBe(OpenIddictConstants.Statuses.Revoked);
        (await GetTokenStatusAsync(id)).ShouldBe(OpenIddictConstants.Statuses.Revoked);
    }

    [Fact]
    public async Task Should_Update_The_Same_Token_Copy_More_Than_Once()
    {
        var token = await InRequestAsync(manager => manager.CreateAsync(CreateTokenDescriptor()).AsTask());

        (await InRequestAsync(manager => manager.TryRedeemAsync(token).AsTask())).ShouldBeTrue();
        (await InRequestAsync(manager => manager.TryRevokeAsync(token).AsTask())).ShouldBeTrue();

        (await GetTokenStatusAsync(((OpenIddictTokenModel)token).Id.ToString())).ShouldBe(OpenIddictConstants.Statuses.Revoked);
    }

    [Fact]
    public async Task Should_Update_A_Token_Copy_Without_A_Concurrency_Stamp()
    {
        var id = await CreateTokenAsync();
        var token = (OpenIddictTokenModel)await FindTokenAsync(id);
        token.ConcurrencyStamp = null;

        (await InRequestAsync(manager => manager.TryRedeemAsync(token).AsTask())).ShouldBeTrue();

        (await GetTokenStatusAsync(id)).ShouldBe(OpenIddictConstants.Statuses.Redeemed);
    }

    [Fact]
    public async Task Should_Reload_A_Token_Cached_Without_A_Concurrency_Stamp()
    {
        var id = await CreateTokenAsync();
        var cachedByOlderVersion = (OpenIddictTokenModel)await FindTokenAsync(id);
        cachedByOlderVersion.ConcurrencyStamp = null;

        await InRequestAsync(manager => manager.RevokeByAuthorizationIdAsync(_testData.Authorization2Id.ToString()).AsTask());
        await _tokenCache.SetAsync($"FindByIdAsync_{id}", cachedByOlderVersion);

        var token = (OpenIddictTokenModel)await FindTokenAsync(id);

        token.Status.ShouldBe(OpenIddictConstants.Statuses.Revoked);
        token.ConcurrencyStamp.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task Should_Read_The_Store_When_The_Cache_Keeps_Returning_A_Token_Without_A_Concurrency_Stamp()
    {
        var id = await CreateTokenAsync();
        var cachedByOlderVersion = (OpenIddictTokenModel)await FindTokenAsync(id);
        cachedByOlderVersion.ConcurrencyStamp = null;

        var cache = Substitute.For<IDistributedCache<OpenIddictTokenModel>>();
        cache.GetOrAddAsync(
                Arg.Any<string>(),
                Arg.Any<Func<Task<OpenIddictTokenModel>>>(),
                Arg.Any<Func<DistributedCacheEntryOptions>>(),
                Arg.Any<bool?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(cachedByOlderVersion));

        var tokenCache = new AbpOpenIddictTokenCache(
            cache,
            GetRequiredService<IDistributedCache<OpenIddictTokenModel[]>>(),
            GetRequiredService<IOpenIddictTokenStore<OpenIddictTokenModel>>(),
            GetRequiredService<IUnitOfWorkManager>());

        var token = await WithUnitOfWorkAsync(() => tokenCache.FindByIdAsync(id, CancellationToken.None).AsTask());

        token.ConcurrencyStamp.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task Should_Throw_A_Concurrency_Exception_For_A_Stale_Token_Outside_A_Unit_Of_Work()
    {
        var id = await CreateTokenAsync();
        var stale = await FindTokenAsync(id);

        await InRequestAsync(manager => manager.RevokeByAuthorizationIdAsync(_testData.Authorization2Id.ToString()).AsTask());

        // Like the token endpoint, which redeems tokens without an ambient unit of work.
        using (var scope = ServiceProvider.CreateScope())
        {
            var tokenManager = scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>();
            await Should.ThrowAsync<OpenIddictExceptions.ConcurrencyException>(tokenManager.UpdateAsync(stale).AsTask());
        }
    }

    [Fact]
    public async Task Should_Not_Update_An_Authorization_With_A_Stale_Copy()
    {
        var id = await CreateAuthorizationAsync();

        var stale = (OpenIddictAuthorizationModel)await FindAuthorizationAsync(id);
        await UpdateAuthorizationPropertiesAsync(id);

        await Should.ThrowAsync<OpenIddictExceptions.ConcurrencyException>(
            WithUnitOfWorkAsync(() => _authorizationManager.UpdateAsync(stale).AsTask()));
    }

    private Task<string> CreateAuthorizationAsync()
    {
        return WithUnitOfWorkAsync(async () =>
        {
            var authorization = await _authorizationManager.CreateAsync(new OpenIddictAuthorizationDescriptor
            {
                ApplicationId = _testData.App1Id.ToString(),
                Subject = "concurrency-subject",
                Type = OpenIddictConstants.AuthorizationTypes.Permanent,
                Status = OpenIddictConstants.Statuses.Valid,
                CreationDate = DateTimeOffset.UtcNow
            });

            return await _authorizationManager.GetIdAsync(authorization);
        });
    }

    private Task<object> FindAuthorizationAsync(string id)
    {
        return WithUnitOfWorkAsync(() => _authorizationManager.FindByIdAsync(id).AsTask());
    }

    private Task UpdateAuthorizationPropertiesAsync(string id)
    {
        return WithUnitOfWorkAsync(async () =>
        {
            var authorization = (OpenIddictAuthorizationModel)await _authorizationManager.FindByIdAsync(id);
            authorization.Properties = "{\"updated\":true}";
            await _authorizationManager.UpdateAsync(authorization);
        });
    }

    private OpenIddictTokenDescriptor CreateTokenDescriptor()
    {
        return new OpenIddictTokenDescriptor
        {
            ApplicationId = _testData.App1Id.ToString(),
            AuthorizationId = _testData.Authorization2Id.ToString(),
            Subject = "concurrency-subject",
            Type = OpenIddictConstants.TokenTypeHints.RefreshToken,
            Status = OpenIddictConstants.Statuses.Valid,
            CreationDate = DateTimeOffset.UtcNow,
            ExpirationDate = DateTimeOffset.UtcNow.AddDays(1)
        };
    }

    private Task<string> CreateTokenAsync()
    {
        return InRequestAsync(async manager => await manager.GetIdAsync(await manager.CreateAsync(CreateTokenDescriptor())));
    }

    private Task<object> FindTokenAsync(string id)
    {
        return InRequestAsync(manager => manager.FindByIdAsync(id).AsTask());
    }

    /// <summary>
    /// Runs the action like a request: in a new scope (so with a new token manager) and a new unit of work.
    /// </summary>
    private async Task<TResult> InRequestAsync<TResult>(Func<IOpenIddictTokenManager, Task<TResult>> action)
    {
        using (var scope = ServiceProvider.CreateScope())
        {
            var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            using (var uow = uowManager.Begin(new AbpUnitOfWorkOptions()))
            {
                var result = await action(scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>());
                await uow.CompleteAsync();
                return result;
            }
        }
    }

    private Task<string> GetTokenStatusAsync(string id)
    {
        return WithUnitOfWorkAsync(async () => (await _tokenRepository.GetAsync(Guid.Parse(id))).Status);
    }
}
