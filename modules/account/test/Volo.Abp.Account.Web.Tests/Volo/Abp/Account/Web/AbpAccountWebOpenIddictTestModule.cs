using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Modularity;
using Volo.Abp.OpenIddict;

namespace Volo.Abp.Account.Web;

[DependsOn(
    typeof(AbpAccountWebTestModule),
    typeof(AbpAccountWebOpenIddictModule)
)]
public class AbpAccountWebOpenIddictTestModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        // The other tests of the assembly run in the same process, so the static claim types are not changed.
        PreConfigure<AbpOpenIddictAspNetCoreOptions>(options =>
        {
            options.UpdateAbpClaimTypes = false;
            options.AddDevelopmentEncryptionAndSigningCertificate = false;
        });

        PreConfigure<OpenIddictServerBuilder>(builder =>
        {
            builder.AddEphemeralEncryptionKey();
            builder.AddEphemeralSigningKey();
        });
    }
}
