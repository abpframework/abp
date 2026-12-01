using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Duende.IdentityModel;
using Microsoft.Extensions.Logging;
using Volo.Abp.Cli.Http;
using Volo.Abp.Cli.ProjectBuilding;
using Volo.Abp.DependencyInjection;
using Volo.Abp.IdentityModel;
using Volo.Abp.Json;
using Volo.Abp.Threading;

namespace Volo.Abp.Cli.Auth;

public class AuthService : IAuthService, ITransientDependency
{
    protected IIdentityModelAuthenticationService AuthenticationService { get; }
    protected ILogger<AuthService> Logger { get; }
    protected CliHttpClientFactory CliHttpClientFactory { get; }
    public RemoteServiceExceptionHandler RemoteServiceExceptionHandler { get; }
    public IJsonSerializer JsonSerializer { get; }
    public ICancellationTokenProvider CancellationTokenProvider { get; }

    public AuthService(
        IIdentityModelAuthenticationService authenticationService,
        ILogger<AuthService> logger,
        ICancellationTokenProvider cancellationTokenProvider,
        CliHttpClientFactory cliHttpClientFactory,
        RemoteServiceExceptionHandler remoteServiceExceptionHandler,
        IJsonSerializer jsonSerializer
    )
    {
        AuthenticationService = authenticationService;
        Logger = logger;
        CancellationTokenProvider = cancellationTokenProvider;
        CliHttpClientFactory = cliHttpClientFactory;
        RemoteServiceExceptionHandler = remoteServiceExceptionHandler;
        JsonSerializer = jsonSerializer;
    }

    public async Task<LoginInfo> GetLoginInfoAsync()
    {
        if (!IsLoggedIn())
        {
            return null;
        }

        var url = $"{CliUrls.AccountAbpIo}api/license/login-info";

        var client = CliHttpClientFactory.CreateClient();

        using (var response = await client.GetHttpResponseMessageWithRetryAsync(url, CancellationTokenProvider.Token, Logger))
        {
            if (!response.IsSuccessStatusCode)
            {
                Logger.LogError($"Remote server returns '{response.StatusCode}'");
                return null;
            }

            await RemoteServiceExceptionHandler.EnsureSuccessfulHttpResponseAsync(response);

            var responseContent = await response.Content.ReadAsStringAsync();

            return JsonSerializer.Deserialize<LoginInfo>(responseContent);
        }
    }

    public async Task LoginAsync(string userName, string password, string organizationName = null)
    {
        var configuration = new IdentityClientConfiguration(
            CliUrls.AccountAbpIo,
            "abpio offline_access",
            "abp-cli",
            null,
            OidcConstants.GrantTypes.Password,
            userName,
            password
        );

        if (!organizationName.IsNullOrWhiteSpace())
        {
            configuration["[o]abp-organization-name"] = organizationName;
        }

        var accessToken = await AuthenticationService.GetAccessTokenAsync(configuration);
        
        if (!Directory.Exists(CliPaths.Root))
        {
            Directory.CreateDirectory(CliPaths.Root);                        
        }
        WriteAccessToken(CliPaths.AccessToken, accessToken);
    }

    public async Task DeviceLoginAsync()
    {
        var configuration = new IdentityClientConfiguration(
            CliUrls.AccountAbpIo,
            "abpio offline_access",
            "abp-cli",
            null,
            OidcConstants.GrantTypes.DeviceCode
        );

        var accessToken = await AuthenticationService.GetAccessTokenAsync(configuration);

        WriteAccessToken(CliPaths.AccessToken, accessToken);
    }

    protected virtual void WriteAccessToken(string path, string accessToken)
    {
        // The token is a bearer credential for abp.io, so only the current user may read it. The file is created
        // with these permissions instead of being restricted after the token is written. On Windows the file inherits
        // the user profile's permissions; the .NET Standard builds keep the default permissions.
#if NET7_0_OR_GREATER
        if (!OperatingSystem.IsWindows())
        {
            const UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            if (File.Exists(path))
            {
                File.SetUnixFileMode(path, mode);
            }

            using var stream = new FileStream(path, new FileStreamOptions
            {
                Mode = FileMode.Create,
                Access = FileAccess.Write,
                UnixCreateMode = mode
            });
            using var writer = new StreamWriter(stream, Encoding.UTF8);
            writer.Write(accessToken);
            return;
        }
#endif
        File.WriteAllText(path, accessToken, Encoding.UTF8);
    }

    public async Task LogoutAsync()
    {
        string accessToken = null;
        if (File.Exists(CliPaths.AccessToken))
        {
            accessToken = File.ReadAllText(CliPaths.AccessToken);
            File.Delete(CliPaths.AccessToken);
        }

        if (File.Exists(CliPaths.Lic))
        {
            if (!string.IsNullOrWhiteSpace(accessToken))
            {
                await LogoutAsync(accessToken);
            }

            File.Delete(CliPaths.Lic);
        }
    }

    public async Task<bool> CheckMultipleOrganizationsAsync(string username)
    {
        var url = $"{CliUrls.AccountAbpIo}api/license/check-multiple-organizations?username={username}";

        var client = CliHttpClientFactory.CreateClient();

        using (var response = await client.GetHttpResponseMessageWithRetryAsync(url, CancellationTokenProvider.Token, Logger))
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new Exception($"ERROR: Remote server returns '{response.StatusCode}'");
            }

            await RemoteServiceExceptionHandler.EnsureSuccessfulHttpResponseAsync(response);

            var responseContent = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<bool>(responseContent);
        }
    }

    private async Task LogoutAsync(string accessToken)
    {
        try
        {
            var client = CliHttpClientFactory.CreateClient();
            var content = new StringContent(
                JsonSerializer.Serialize(new { token = accessToken }),
                Encoding.UTF8, "application/json"
            );

            using (var response = await client.PostAsync(CliConsts.LogoutUrl, content, CancellationTokenProvider.Token))
            {
                if (!response.IsSuccessStatusCode)
                {
                    Logger.LogWarning(
                        $"Cannot logout from remote service! Response: {response.StatusCode}-{response.ReasonPhrase}"
                    );
                }
            }
        }
        catch (Exception e)
        {
            Logger.LogWarning($"Error occured while logging out from remote service. {e.Message}");
        }
    }

    public static bool IsLoggedIn()
    {
        return File.Exists(CliPaths.AccessToken);
    }
}
