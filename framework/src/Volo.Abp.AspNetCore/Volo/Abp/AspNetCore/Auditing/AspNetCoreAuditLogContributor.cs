using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Volo.Abp.AspNetCore.ExceptionHandling;
using Volo.Abp.AspNetCore.WebClientInfo;
using Volo.Abp.Auditing;
using Volo.Abp.DependencyInjection;

namespace Volo.Abp.AspNetCore.Auditing;

public class AspNetCoreAuditLogContributor : AuditLogContributor, ITransientDependency
{
    public ILogger<AspNetCoreAuditLogContributor> Logger { get; set; }

    public AspNetCoreAuditLogContributor()
    {
        Logger = NullLogger<AspNetCoreAuditLogContributor>.Instance;
    }

    public override void PreContribute(AuditLogContributionContext context)
    {
        var httpContext = context.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext;
        if (httpContext == null)
        {
            return;
        }

        // HttpContext.WebSockets writes to the feature collection on every read when the request has no
        // websocket feature, which breaks other threads reading the same HttpContext (e.g. Blazor prerendering).
        if (httpContext.Features.Get<IHttpWebSocketFeature>()?.IsWebSocketRequest == true)
        {
            return;
        }

        if (context.AuditInfo.HttpMethod == null)
        {
            context.AuditInfo.HttpMethod = httpContext.Request.Method;
        }

        if (context.AuditInfo.Url == null)
        {
            context.AuditInfo.Url = GetUrl(context, httpContext);
        }

        var clientInfoProvider = context.ServiceProvider.GetRequiredService<IWebClientInfoProvider>();
        if (context.AuditInfo.ClientIpAddress == null)
        {
            context.AuditInfo.ClientIpAddress = clientInfoProvider.ClientIpAddress;
        }

        if (context.AuditInfo.BrowserInfo == null)
        {
            context.AuditInfo.BrowserInfo = clientInfoProvider.BrowserInfo;
        }

        //TODO: context.AuditInfo.ClientName
    }

    public override void PostContribute(AuditLogContributionContext context)
    {
        if (context.AuditInfo.HttpStatusCode != null)
        {
            return;
        }

        var httpContext = context.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext;
        if (httpContext == null)
        {
            return;
        }

        if (context.AuditInfo.Exceptions.Any())
        {
            var httpExceptionStatusCodeFinder = context.ServiceProvider.GetRequiredService<IHttpExceptionStatusCodeFinder>();
            foreach (var auditInfoException in context.AuditInfo.Exceptions)
            {
                var statusCode = httpExceptionStatusCodeFinder.GetStatusCode(httpContext, auditInfoException);
                context.AuditInfo.HttpStatusCode = (int) statusCode;
            }

            if (context.AuditInfo.HttpStatusCode != null)
            {
                return;
            }
        }

        context.AuditInfo.HttpStatusCode = httpContext.Response.StatusCode;
    }

    protected virtual string GetUrl(AuditLogContributionContext context, HttpContext httpContext)
    {
        var options = context.ServiceProvider.GetRequiredService<IOptions<AbpAspNetCoreAuditingUrlOptions>>();
        var stringBuilder = new StringBuilder();

        if (options.Value.IncludeSchema)
        {
            stringBuilder.Append(httpContext.Request.Scheme);
            stringBuilder.Append("://");
        }
        
        if (options.Value.IncludeHost)
        {
            stringBuilder.Append(httpContext.Request.Host.Host);
        }
        
        stringBuilder.Append(httpContext.Request.Path.ToString());
        
        if (options.Value.IncludeQuery)
        {
            stringBuilder.Append(GetQueryString(httpContext.Request.QueryString, options.Value.ExcludedQueryParameters));
        }
        
        return stringBuilder.ToString();
    }

    protected virtual string GetQueryString(QueryString queryString, ICollection<string> excludedParameters)
    {
        if (!queryString.HasValue || excludedParameters.Count == 0)
        {
            return queryString.ToString();
        }

        // Only the excluded parameters are removed, the others are kept as they were sent.
        var parameters = queryString.Value!.Substring(1).Split('&');
        var includedParameters = parameters
            .Where(parameter => !excludedParameters.Contains(Uri.UnescapeDataString(parameter.Split('=', 2)[0].Replace('+', ' '))))
            .ToArray();

        if (includedParameters.Length == parameters.Length)
        {
            return queryString.ToString();
        }

        return includedParameters.Length == 0 ? string.Empty : new QueryString("?" + string.Join("&", includedParameters)).ToString();
    }
}
