using System;
using System.IO;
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
