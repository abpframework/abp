using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;

namespace Volo.Abp.OpenIddict.Logging;

/// <summary>
/// OpenIddict logs the extracted token request, so the sensitive parameters are removed before that
/// and put back by <see cref="RestoreSensitiveTokenRequestParameters"/> before the request is validated.
/// </summary>
public class HideSensitiveTokenRequestParameters : IOpenIddictServerHandler<OpenIddictServerEvents.ExtractTokenRequestContext>
{
    public const string PropertyPrefix = ".abp_sensitive_parameter:";

    public static OpenIddictServerHandlerDescriptor Descriptor { get; }
        = OpenIddictServerHandlerDescriptor.CreateBuilder<OpenIddictServerEvents.ExtractTokenRequestContext>()
            .UseSingletonHandler<HideSensitiveTokenRequestParameters>()
            .SetOrder(OpenIddictServerAspNetCoreHandlers.ExtractPostRequest<OpenIddictServerEvents.ExtractTokenRequestContext>.Descriptor.Order + 1_000)
            .SetType(OpenIddictServerHandlerType.Custom)
            .Build();

    protected IOptions<AbpOpenIddictAspNetCoreOptions> Options { get; }

    public HideSensitiveTokenRequestParameters(IOptions<AbpOpenIddictAspNetCoreOptions> options)
    {
        Options = options;
    }

    public virtual ValueTask HandleAsync(OpenIddictServerEvents.ExtractTokenRequestContext context)
    {
        Check.NotNull(context, nameof(context));

        if (context.Request == null)
        {
            return default;
        }

        foreach (var name in Options.Value.SensitiveTokenRequestParameters)
        {
            var value = context.Request.GetParameter(name);
            if (value == null)
            {
                continue;
            }

            context.Transaction.Properties[PropertyPrefix + name] = value.Value;
            context.Request.RemoveParameter(name);
        }

        return default;
    }
}
