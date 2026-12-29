using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using Volo.Abp.DependencyInjection;

namespace Volo.Abp.OpenIddict;

public class AbpOpenIddictRequestHelper : ITransientDependency
{
    public virtual Task<OpenIddictRequest> GetFromReturnUrlAsync(string returnUrl)
    {
        if (!returnUrl.IsNullOrWhiteSpace())
        {
            var qm = returnUrl.IndexOf("?", StringComparison.Ordinal);
            if (qm > 0)
            {
                return Task.FromResult(new OpenIddictRequest(returnUrl.Substring(qm + 1)
                    .Split("&")
                    .Select(x =>
                        x.Split("=").Length == 2
                            ? new KeyValuePair<string, string>(x.Split("=")[0], WebUtility.UrlDecode(x.Split("=")[1]))
                            : new KeyValuePair<string, string>(null, null))
                    .Where(x => x.Key != null)));
            }
        }

        return Task.FromResult<OpenIddictRequest>(null);
    }

    /// <summary>
    /// Gets the request from the return URL only if the return URL is an authorization endpoint of the application.
    /// Returns null for the other pages, their query string parameters are not the parameters of an authorization request.
    /// </summary>
    public virtual async Task<OpenIddictRequest> GetFromAuthorizationReturnUrlAsync(string returnUrl, HttpContext httpContext)
    {
        if (returnUrl.IsNullOrWhiteSpace())
        {
            return null;
        }

        returnUrl = returnUrl.Split('#')[0];
        return IsAuthorizationEndpoint(returnUrl, httpContext) ? await GetFromReturnUrlAsync(returnUrl) : null;
    }

    protected virtual bool IsAuthorizationEndpoint(string returnUrl, HttpContext httpContext)
    {
        // Only the paths are compared. The scheme and host of the request can be different behind a reverse proxy.
        var baseUri = new Uri("http://localhost" + httpContext.Request.PathBase.ToUriComponent().EnsureEndsWith('/'));
        var path = GetPathOrNull(baseUri, returnUrl);

        return path != null && httpContext.RequestServices
            .GetRequiredService<IOptionsMonitor<OpenIddictServerOptions>>().CurrentValue
            .AuthorizationEndpointUris
            .Any(endpoint => path.Equals(GetPathOrNull(baseUri, endpoint.OriginalString), StringComparison.OrdinalIgnoreCase));
    }

    private static string GetPathOrNull(Uri baseUri, string url)
    {
        // A path that starts with a slash is an absolute file URI on Unix if the kind is not specified.
        var uriKind = url.StartsWith('/') ? UriKind.Relative : UriKind.RelativeOrAbsolute;

        return Uri.TryCreate(url.RemovePreFix("~/"), uriKind, out var uri) && Uri.TryCreate(baseUri, uri, out uri)
            ? uri.AbsolutePath.RemovePostFix("/")
            : null;
    }
}
