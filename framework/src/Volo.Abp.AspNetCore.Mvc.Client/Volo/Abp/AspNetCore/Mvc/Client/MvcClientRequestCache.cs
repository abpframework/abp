using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Http;

namespace Volo.Abp.AspNetCore.Mvc.Client;

// The components of a Blazor Server circuit use the same HttpContext in parallel, and HttpContext.Items is not thread-safe.
internal class MvcClientRequestCache
{
    // ASP.NET Core doesn't reuse an HttpContext for another request when the IHttpContextAccessor is registered.
    private static readonly ConditionalWeakTable<HttpContext, MvcClientRequestCache> Caches = new();

    private readonly ConcurrentDictionary<string, object> _items = new();

    public static MvcClientRequestCache? GetOrNull(HttpContext? httpContext)
    {
        return httpContext == null ? null : Caches.GetOrCreateValue(httpContext);
    }

    public T? GetOrNull<T>(string key)
        where T : class
    {
        return _items.TryGetValue(key, out var value) ? value as T : null;
    }

    public void Set(string key, object value)
    {
        _items[key] = value;
    }
}
