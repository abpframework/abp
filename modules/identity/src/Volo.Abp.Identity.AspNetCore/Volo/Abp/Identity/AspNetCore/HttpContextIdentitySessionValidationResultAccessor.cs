using System.Collections.Generic;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Volo.Abp.DependencyInjection;

namespace Volo.Abp.Identity.AspNetCore;

[Dependency(ReplaceServices = true)]
public class HttpContextIdentitySessionValidationResultAccessor : IIdentitySessionValidationResultAccessor, ITransientDependency
{
    public const string HttpContextItemName = "__AbpIdentitySessionValidationResults";

    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpContextIdentitySessionValidationResultAccessor(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public bool? GetOrNull(string sessionId)
    {
        return GetResults()?.TryGetValue(sessionId, out var isValid) == true ? isValid : null;
    }

    public void Set(string sessionId, bool isValid)
    {
        var httpContext = GetHttpContextOrNull();
        if (httpContext == null)
        {
            return;
        }

        var results = GetResults();
        if (results == null)
        {
            results = new Dictionary<string, bool>();
            httpContext.Items[HttpContextItemName] = results;
        }

        results[sessionId] = isValid;
    }

    private Dictionary<string, bool> GetResults()
    {
        return GetHttpContextOrNull()?.Items[HttpContextItemName] as Dictionary<string, bool>;
    }

    private HttpContext GetHttpContextOrNull()
    {
        // A hub connection uses the same HttpContext until it ends, so a session revoked in the meantime would still be valid.
        var httpContext = _httpContextAccessor.HttpContext;
        return httpContext?.GetEndpoint()?.Metadata.GetMetadata<HubMetadata>() == null ? httpContext : null;
    }
}
