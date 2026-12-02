using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using Volo.Abp.Autofac;
using Volo.Abp.Http.Client;
using Volo.Abp.Http.Client.IdentityModel;
using Volo.Abp.Modularity;

namespace MyCompanyName.MyProjectName.HttpApi.Client.ConsoleTestApp;

[DependsOn(
    typeof(AbpAutofacModule),
    typeof(MyProjectNameHttpApiClientModule),
    typeof(AbpHttpClientIdentityModelModule)
    )]
public class MyProjectNameConsoleApiClientModule : AbpModule
{
    public override void PreConfigureServices(ServiceConfigurationContext context)
    {
        PreConfigure<AbpHttpClientBuilderOptions>(options =>
        {
            options.ProxyClientBuildActions.Add((remoteServiceName, clientBuilder) =>
            {
                clientBuilder.AddResilienceHandler("retry", builder =>
                {
                    builder.AddRetry(new HttpRetryStrategyOptions
                    {
                        MaxRetryAttempts = 3,
                        Delay = TimeSpan.FromSeconds(2),
                        BackoffType = DelayBackoffType.Exponential,
                        UseJitter = false,
                        ShouldHandle = static args =>
                        {
                            if (args.Outcome.Exception is HttpRequestException)
                            {
                                return ValueTask.FromResult(true);
                            }

                            if (args.Outcome.Result is HttpResponseMessage response)
                            {
                                var statusCode = (int)response.StatusCode;
                                return ValueTask.FromResult(statusCode == (int)HttpStatusCode.RequestTimeout || statusCode >= 500);
                            }

                            return ValueTask.FromResult(false);
                        }
                    });
                });
            });
        });
    }
}
