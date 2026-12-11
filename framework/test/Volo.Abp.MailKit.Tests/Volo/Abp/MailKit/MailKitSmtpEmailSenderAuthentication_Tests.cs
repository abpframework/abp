using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MailKit.Net.Smtp;
using MailKit.Security;
using NSubstitute;
using Shouldly;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.Emailing.Smtp;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Testing;
using Xunit;

namespace Volo.Abp.MailKit;

public class MailKitSmtpEmailSenderAuthentication_Tests : AbpIntegratedTest<AbpMailKitTestModule>
{
    [Theory]
    [InlineData("user", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public async Task Should_Only_Authenticate_With_A_User_Name(string userName, bool shouldAuthenticate)
    {
        var configuration = Substitute.For<ISmtpEmailSenderConfiguration>();
        configuration.GetHostAsync().Returns("smtp.test.com");
        configuration.GetPortAsync().Returns(587);
        configuration.GetUseDefaultCredentialsAsync().Returns(false);
        configuration.GetUserNameAsync().Returns(userName);
        configuration.GetPasswordAsync().Returns("password");

        var sender = new TestMailKitSmtpEmailSender(configuration);
        var client = new RecordingSmtpClient();

        await sender.ConfigureAsync(client);

        client.Connected.ShouldBeTrue();
        client.Authenticated.ShouldBe(shouldAuthenticate);
    }

    private class TestMailKitSmtpEmailSender : MailKitSmtpEmailSender
    {
        public TestMailKitSmtpEmailSender(ISmtpEmailSenderConfiguration configuration)
            : base(Substitute.For<ICurrentTenant>(), configuration, Substitute.For<IBackgroundJobManager>(),
                Microsoft.Extensions.Options.Options.Create(new AbpMailKitOptions { SecureSocketOption = SecureSocketOptions.None }))
        {
        }

        public Task ConfigureAsync(SmtpClient client)
        {
            return ConfigureClient(client);
        }
    }

    private class RecordingSmtpClient : SmtpClient
    {
        public bool Connected { get; private set; }

        public bool Authenticated { get; private set; }

        public override Task ConnectAsync(string host, int port = 0, SecureSocketOptions options = SecureSocketOptions.Auto, CancellationToken cancellationToken = default)
        {
            Connected = true;
            return Task.CompletedTask;
        }

        public override Task AuthenticateAsync(Encoding encoding, ICredentials credentials, CancellationToken cancellationToken = default)
        {
            Authenticated = true;
            return Task.CompletedTask;
        }
    }
}
