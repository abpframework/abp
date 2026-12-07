using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Http;
using Volo.Abp.MultiTenancy;

namespace Volo.Abp.UI.Navigation.Urls;

public class AppUrlProvider : IAppUrlProvider, ITransientDependency
{
    protected AppUrlOptions Options { get; }
    protected IMultiTenantUrlProvider MultiTenantUrlProvider { get; }
    public ILogger<AppUrlProvider> Logger { get; set; }

    public AppUrlProvider(
        IOptions<AppUrlOptions> options,
        IMultiTenantUrlProvider multiTenantUrlProvider)
    {
        MultiTenantUrlProvider = multiTenantUrlProvider;
        Options = options.Value;
        Logger = NullLogger<AppUrlProvider>.Instance;
    }

    public virtual async Task<string> GetUrlAsync(string appName, string? urlName = null)
    {
        return await MultiTenantUrlProvider.GetUrlAsync(
            await GetConfiguredUrl(
                appName,
                urlName
            )
        );
    }

    public virtual async Task<bool> IsRedirectAllowedUrlAsync(string url)
    {
        var redirectAllowedUrls = new List<string>();
        foreach (var redirectAllowedUrl in Options.RedirectAllowedUrls)
        {
            var normalizedUrl = await NormalizeUrlAsync(redirectAllowedUrl);
            if (!normalizedUrl.IsNullOrWhiteSpace())
            {
                redirectAllowedUrls.Add(normalizedUrl!);
            }
        }
        var allow = !IsAmbiguousUrl(url) &&
                    redirectAllowedUrls.Any(x => MatchesAllowedUrl(url, x) || UrlHelpers.IsSubdomainOf(url, x));
        if (!allow)
        {
            Logger.LogError($"Invalid RedirectUrl: {url}, Use {nameof(AppUrlProvider)} to configure it!");
        }
        return allow;
    }

    protected virtual bool IsAmbiguousUrl(string url)
    {
        // Relative URLs are checked by the caller as local URLs. Control characters, a backslash before the query
        // and user info make browsers and servers read the URL differently, and a redirect URL never needs them.
        var queryOrFragmentStart = url.IndexOfAny(['?', '#']);
        return url.StartsWith("/", StringComparison.Ordinal) ||
               url.StartsWith("\\", StringComparison.Ordinal) ||
               url.Any(char.IsControl) ||
               (queryOrFragmentStart < 0 ? url : url.Substring(0, queryOrFragmentStart)).Contains('\\') ||
               (Uri.TryCreate(url, UriKind.Absolute, out var uri) && !uri.UserInfo.IsNullOrEmpty());
    }

    protected virtual bool MatchesAllowedUrl(string url, string allowedUrl)
    {
        // An allowed URL that is only a site, like "https://example.com", matches the same scheme, host and port,
        // so the URL must continue with a path, query or fragment after it.
        var isSite = IsSiteUrl(allowedUrl.RemovePostFix("/"));
        if (url.StartsWith(allowedUrl, StringComparison.OrdinalIgnoreCase) &&
            (url.Length == allowedUrl.Length || !isSite || allowedUrl.EndsWith("/", StringComparison.Ordinal) || url[allowedUrl.Length] is '/' or '?' or '#'))
        {
            return true;
        }

        // The same site can also be written with its default port, like "https://example.com:443/path".
        return isSite &&
               Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
               Uri.TryCreate(allowedUrl, UriKind.Absolute, out var allowedUri) &&
               uri.Scheme == allowedUri.Scheme &&
               uri.Host == allowedUri.Host &&
               uri.Port == allowedUri.Port;
    }

    protected virtual bool IsSiteUrl(string url)
    {
        var authorityStart = url.IndexOf("://", StringComparison.Ordinal);
        return authorityStart > 0 && url.IndexOfAny(['/', '?', '#'], authorityStart + 3) < 0;
    }

    public virtual async Task<string?> NormalizeUrlAsync(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return url;
        }

        return await MultiTenantUrlProvider.GetUrlAsync(url!);
    }

    protected virtual async Task<string> GetConfiguredUrl(string appName, string? urlName)
    {
        var url = await GetUrlOrNullAsync(appName, urlName);
        if (!url.IsNullOrEmpty())
        {
            return url!;
        }

        if (!urlName.IsNullOrEmpty())
        {
            throw new AbpException(
                $"Url, named '{urlName}', for the application '{appName}' was not configured. Use {nameof(AppUrlOptions)} to configure it!"
            );
        }

        throw new AbpException(
            $"RootUrl for the application '{appName}' was not configured. Use {nameof(AppUrlOptions)} to configure it!"
        );
    }

    public Task<string?> GetUrlOrNullAsync([NotNull] string appName, string? urlName = null)
    {
        var app = Options.Applications[appName];

        if (urlName.IsNullOrEmpty())
        {
            return Task.FromResult(app.RootUrl);
        }

        var url = app.Urls.GetOrDefault(urlName!);

        if (app.RootUrl == null)
        {
            return Task.FromResult(url);
        }

        return Task.FromResult<string?>(app.RootUrl.EnsureEndsWith('/') + url);
    }
}
