using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace Volo.Abp.OpenIddict.Logging;

public class RestoreSensitiveTokenRequestParameters : IOpenIddictServerHandler<OpenIddictServerEvents.ValidateTokenRequestContext>
{
    public static OpenIddictServerHandlerDescriptor Descriptor { get; }
        = OpenIddictServerHandlerDescriptor.CreateBuilder<OpenIddictServerEvents.ValidateTokenRequestContext>()
            .UseSingletonHandler<RestoreSensitiveTokenRequestParameters>()
            .SetOrder(int.MinValue + 50_000)
            .SetType(OpenIddictServerHandlerType.Custom)
            .Build();

    protected IOptions<AbpOpenIddictAspNetCoreOptions> Options { get; }

    public RestoreSensitiveTokenRequestParameters(IOptions<AbpOpenIddictAspNetCoreOptions> options)
    {
        Options = options;
    }

    public virtual ValueTask HandleAsync(OpenIddictServerEvents.ValidateTokenRequestContext context)
    {
        Check.NotNull(context, nameof(context));

        // The logged request may be formatted later, so the values are put on a copy of it.
        OpenIddictRequest request = null;
        foreach (var name in Options.Value.SensitiveTokenRequestParameters)
        {
            var key = HideSensitiveTokenRequestParameters.PropertyPrefix + name;
            if (context.Transaction.Properties.Remove(key, out var value) && value is OpenIddictParameter parameter)
            {
                request ??= new OpenIddictRequest(context.Request.GetParameters());
                request.SetParameter(name, parameter);
            }
        }

        if (request != null)
        {
            context.Request = request;
        }

        return default;
    }
}
