using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;

namespace Volo.Abp.AspNetCore.SignalR.Authentication;

/// <summary>
/// SignalR authorizes a hub method with the arguments sent by the client,
/// but the hub filters also get the arguments provided by the server.
/// </summary>
internal static class HubMethodArgumentHelper
{
    public static HubInvocationContext WithClientArguments(HubInvocationContext context)
    {
        var parameters = context.HubMethod.GetParameters();
        if (!parameters.Any(IsProvidedByServer))
        {
            return context;
        }

        var clientArguments = context.HubMethodArguments.Where((_, index) => !IsProvidedByServer(parameters[index])).ToArray();
        return new HubInvocationContext(context.Context, context.ServiceProvider, context.Hub, context.HubMethod, clientArguments);
    }

    // Services without an attribute are not handled, since AbpAspNetCoreSignalRModule sets DisableImplicitFromServicesParameters.
    private static bool IsProvidedByServer(ParameterInfo parameter)
    {
        return parameter.ParameterType == typeof(CancellationToken) ||
               IsStream(parameter.ParameterType) ||
               parameter.GetCustomAttributes(true).Any(x => x is IFromServiceMetadata or FromKeyedServicesAttribute);
    }

    private static bool IsStream(Type type)
    {
        return type.GetInterfaces().Append(type).Where(x => x.IsGenericType).Select(x => x.GetGenericTypeDefinition())
            .Any(x => x == typeof(IAsyncEnumerable<>) || x == typeof(ChannelReader<>));
    }
}
