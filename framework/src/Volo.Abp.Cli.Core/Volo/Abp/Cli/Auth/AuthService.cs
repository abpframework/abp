using System;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
#if NET7_0_OR_GREATER
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
#endif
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
        var directory = Path.GetDirectoryName(path);
        if (!directory.IsNullOrEmpty())
        {
            Directory.CreateDirectory(directory);
        }

        // The token is a bearer credential for abp.io, so only the current user may read it. The file gets these
        // permissions before the token is written into it.
#if NET7_0_OR_GREATER
        if (OperatingSystem.IsWindows())
        {
            WriteWindowsAccessToken(path, accessToken);
            return;
        }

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
#else
        // The .NET Standard builds have no managed API for Unix file modes. On Windows they keep the permissions
        // of the user profile, as the access control API is not part of .NET Standard.
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            if (!File.Exists(path))
            {
                File.WriteAllText(path, string.Empty);
            }

            if (UnixChmod(path, UnixUserReadWriteMode) != 0)
            {
                throw new IOException($"Could not restrict the permissions of {path} (error {Marshal.GetLastWin32Error()}).");
            }
        }

        File.WriteAllText(path, accessToken, Encoding.UTF8);
#endif
    }

#if NET7_0_OR_GREATER
    [SupportedOSPlatform("windows")]
    private static void WriteWindowsAccessToken(string path, string accessToken)
    {
        // Only the current user, the system and administrators keep access, as for other private credential files.
        var security = new FileSecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var identity in new IdentityReference[]
                 {
                     WindowsIdentity.GetCurrent().User!,
                     new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
                     new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null)
                 })
        {
            security.AddAccessRule(new FileSystemAccessRule(identity, FileSystemRights.FullControl, AccessControlType.Allow));
        }

        var file = new FileInfo(path);
        if (file.Exists)
        {
            file.SetAccessControl(security);
        }

        using var stream = file.Create(FileMode.Create, FileSystemRights.Write | FileSystemRights.ReadPermissions,
            FileShare.None, 4096, FileOptions.None, security);
        using var writer = new StreamWriter(stream, Encoding.UTF8);
        writer.Write(accessToken);
    }
#else
    private const int UnixUserReadWriteMode = 0x180; // 0600

    [DllImport("libc", EntryPoint = "chmod", SetLastError = true)]
    private static extern int UnixChmod(string path, int mode);
#endif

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
