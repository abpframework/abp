using System;
using System.IO;
using System.Security.Principal;
using System.Security.AccessControl;
using System.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Volo.Abp.IdentityModel;
using Volo.Abp.Json;
using Volo.Abp.Threading;
using Xunit;

namespace Volo.Abp.Cli.Auth;

public class AuthService_Tests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "abp-cli-auth-tests", Guid.NewGuid().ToString("N"));

    public AuthService_Tests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Access_Token_Should_Only_Be_Readable_By_The_Current_User(bool existing)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var path = Path.Combine(_directory, "access-token.bin");
        if (existing)
        {
            File.WriteAllText(path, "previous token");
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
        }

        new TestAuthService().Write(path, "token");

        File.ReadAllText(path).ShouldBe("token");
        File.GetUnixFileMode(path).ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    [Fact]
    public void Access_Token_Folder_Should_Be_Created()
    {
        var path = Path.Combine(_directory, "missing", "access-token.bin");

        new TestAuthService().Write(path, "token");

        File.ReadAllText(path).ShouldBe("token");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Access_Token_Should_Only_Be_Accessible_By_The_User_System_And_Administrators_On_Windows(bool existing)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var path = Path.Combine(_directory, "access-token.bin");
        if (existing)
        {
            File.WriteAllText(path, "previous token");
        }

        new TestAuthService().Write(path, "token");

        File.ReadAllText(path).ShouldBe("token");
        var security = new FileInfo(path).GetAccessControl();
        security.AreAccessRulesProtected.ShouldBeTrue();
        security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
            .Select(x => x.IdentityReference.Value)
            .ShouldBe(new[]
            {
                WindowsIdentity.GetCurrent().User!.Value,
                new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null).Value,
                new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null).Value
            }, ignoreOrder: true);
    }

    private class TestAuthService : AuthService
    {
        public TestAuthService()
            : base(Substitute.For<IIdentityModelAuthenticationService>(), NullLogger<AuthService>.Instance,
                Substitute.For<ICancellationTokenProvider>(), null!, null!, Substitute.For<IJsonSerializer>())
        {
        }

        public void Write(string path, string accessToken) => WriteAccessToken(path, accessToken);
    }
}
