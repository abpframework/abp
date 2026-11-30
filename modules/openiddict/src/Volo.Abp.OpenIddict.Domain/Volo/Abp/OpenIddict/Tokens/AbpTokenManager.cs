using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Core;

namespace Volo.Abp.OpenIddict.Tokens;

public class AbpTokenManager : OpenIddictTokenManager<OpenIddictTokenModel>
{
    protected AbpOpenIddictIdentifierConverter IdentifierConverter { get; }

    /// <summary>
    /// The concurrency stamps of the tokens when they were first read (or last updated) by this (scoped) manager.
    /// The token endpoint validates a token and reads it again to redeem it. The distributed cache can return a newer
    /// version for the second read, so a token is only redeemed in the version this manager validated, as with
    /// OpenIddict's own scoped entity cache that returns the same instance in a scope.
    /// </summary>
    protected ConcurrentDictionary<Guid, string> ReadConcurrencyStamps { get; } = new();

    public AbpTokenManager(
        [NotNull] [ItemNotNull] IOpenIddictTokenCache<OpenIddictTokenModel> cache,
        [NotNull] [ItemNotNull] ILogger<OpenIddictTokenManager<OpenIddictTokenModel>> logger,
        [NotNull] [ItemNotNull] IOptionsMonitor<OpenIddictCoreOptions> options,
        [NotNull] IOpenIddictTokenStore<OpenIddictTokenModel> resolver,
        AbpOpenIddictIdentifierConverter identifierConverter)
        : base(cache, logger, options, resolver)
    {
        IdentifierConverter = identifierConverter;
    }

    public async override ValueTask<OpenIddictTokenModel> FindByIdAsync(string identifier, CancellationToken cancellationToken = default)
    {
        return RememberConcurrencyStamp(await base.FindByIdAsync(identifier, cancellationToken));
    }

    public async override ValueTask<OpenIddictTokenModel> FindByReferenceIdAsync(string identifier, CancellationToken cancellationToken = default)
    {
        return RememberConcurrencyStamp(await base.FindByReferenceIdAsync(identifier, cancellationToken));
    }

    public async override ValueTask<bool> TryRedeemAsync(OpenIddictTokenModel token, CancellationToken cancellationToken = default)
    {
        Check.NotNull(token, nameof(token));

        if (ReadConcurrencyStamps.TryGetValue(token.Id, out var concurrencyStamp))
        {
            if (token.ConcurrencyStamp.IsNullOrEmpty())
            {
                token.ConcurrencyStamp = concurrencyStamp;
            }
            else if (token.ConcurrencyStamp != concurrencyStamp)
            {
                // Either another request updated the token since this manager read it,
                // or the token is a copy read before this manager updated it.
                Logger.LogDebug("The token '{Identifier}' can't be redeemed because it was updated since it was read.", token.Id);
                return false;
            }
        }

        return await base.TryRedeemAsync(token, cancellationToken);
    }

    public async override ValueTask UpdateAsync(OpenIddictTokenModel token, CancellationToken cancellationToken = default)
    {
        if (!Options.CurrentValue.DisableEntityCaching)
        {
            var entity = await Store.FindByIdAsync(IdentifierConverter.ToString(token.Id), cancellationToken);
            if (entity != null)
            {
                await Cache.RemoveAsync(entity, cancellationToken);
            }
        }

        await base.UpdateAsync(token, cancellationToken);

        if (!token.ConcurrencyStamp.IsNullOrEmpty())
        {
            ReadConcurrencyStamps[token.Id] = token.ConcurrencyStamp;
        }
    }

    protected virtual OpenIddictTokenModel RememberConcurrencyStamp(OpenIddictTokenModel token)
    {
        if (token != null && !token.ConcurrencyStamp.IsNullOrEmpty())
        {
            ReadConcurrencyStamps.TryAdd(token.Id, token.ConcurrencyStamp);
        }

        return token;
    }
}
