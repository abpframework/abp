using System.Net.Http;
using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Authorization;
using Volo.Abp.Caching;
using Volo.Abp.Features;
using Volo.Abp.Http.Client;
using Volo.Abp.Localization;
using Volo.Abp.Modularity;
using Volo.Abp.Security.Claims;
using Volo.Abp.VirtualFileSystem;

namespace Volo.Abp.AspNetCore.Mvc.Client;

[DependsOn(
    typeof(AbpHttpClientModule),
    typeof(AbpAspNetCoreMvcContractsModule),
    typeof(AbpCachingModule),
    typeof(AbpLocalizationModule),
    typeof(AbpAuthorizationModule),
    typeof(AbpFeaturesModule),
    typeof(AbpVirtualFileSystemModule)
)]
public class AbpAspNetCoreMvcClientCommonModule : AbpModule
{
    public const string RemoteServiceName = "AbpMvcClient";

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddStaticHttpClientProxies(typeof(AbpAspNetCoreMvcContractsModule).Assembly, RemoteServiceName);

        Configure<AbpVirtualFileSystemOptions>(options =>
        {
            options.FileSets.AddEmbedded<AbpAspNetCoreMvcClientCommonModule>();
        });

        Configure<AbpLocalizationOptions>(options =>
        {
            options.GlobalContributors.Add<RemoteLocalizationContributor>();
        });

        var abpClaimsPrincipalFactoryOptions = context.Services.ExecutePreConfiguredActions<AbpClaimsPrincipalFactoryOptions>();
        if (abpClaimsPrincipalFactoryOptions.IsRemoteRefreshEnabled)
        {
            context.Services.AddTransient<RemoteDynamicClaimsPrincipalContributor>();
            context.Services.AddTransient<RemoteDynamicClaimsPrincipalContributorCache>();

            // The handler is shared by all users, so it must not keep the cookies of a response.
            // The browser manages the cookies itself and doesn't support this option.
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Create("BROWSER")))
            {
                context.Services.AddHttpClient(RemoteDynamicClaimsPrincipalContributorCache.HttpClientName)
                    .ConfigurePrimaryHttpMessageHandler((handler, _) =>
                    {
                        switch (handler)
                        {
#if NET
                            case SocketsHttpHandler socketsHttpHandler:
                                socketsHttpHandler.UseCookies = false;
                                break;
#endif
                            case HttpClientHandler httpClientHandler:
                                httpClientHandler.UseCookies = false;
                                break;
                        }
                    });
            }
        }
    }
}
