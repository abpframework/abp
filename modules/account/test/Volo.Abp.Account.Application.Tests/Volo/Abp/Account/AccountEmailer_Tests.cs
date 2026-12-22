using System;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Localization;
using NSubstitute;
using Shouldly;
using Volo.Abp.Account.Emailing;
using Volo.Abp.Emailing;
using Volo.Abp.Account.Localization;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.TextTemplating;
using Volo.Abp.UI.Navigation.Urls;
using Xunit;

namespace Volo.Abp.Account;

public class AccountEmailer_Tests : AbpAccountApplicationTestBase
{
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.AddSingleton(_emailSender);
        services.Configure<AppUrlOptions>(options => options.Applications["MVC"].RootUrl = "https://app.test");
    }

    [Theory]
    [InlineData("/\"><a href=\"https://evil.test\">Click</a>", "#\"><img src=x onerror=alert(1)>")]
    [InlineData("/connect/authorize?client_id=app&redirect_uri=https%3A%2F%2Fapp.test&scope=openid", "#top")]
    [InlineData("/home?a=1&b=2", "")]
    public async Task SendPasswordResetLinkAsync_Should_Encode_The_Return_Url(string returnUrl, string returnUrlHash)
    {
        string body = null;
        await _emailSender.SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Do<string>(x => body = x), Arg.Any<bool>(), Arg.Any<AdditionalEmailSendingArgs>());

        var user = new IdentityUser(Guid.NewGuid(), "john", "john@abp.io");
        await GetRequiredService<IAccountEmailer>().SendPasswordResetLinkAsync(user, "reset token", "MVC", returnUrl, returnUrlHash);

        body.ShouldNotBeNull();
        body.ShouldNotContain("evil.test\">");
        body.ShouldNotContain("<img");

        var links = Regex.Matches(body, "href=\"([^\"]*)\"");
        links[0].Groups[1].Value.ShouldContain("&amp;returnUrl=");
        links.Count.ShouldBe(1);
        var query = QueryHelpers.ParseQuery(new Uri(WebUtility.HtmlDecode(links[0].Groups[1].Value)).Query);
        query["resetToken"].ToString().ShouldBe("reset token");
        query["returnUrl"].ToString().ShouldBe(returnUrl);
        if (returnUrlHash.IsNullOrEmpty())
        {
            query.ContainsKey("returnUrlHash").ShouldBeFalse();
        }
        else
        {
            query["returnUrlHash"].ToString().ShouldBe(returnUrlHash);
        }
    }
}

public class AccountEmailer_CustomNormalizeReturnUrl_Tests : AbpAccountApplicationTestBase
{
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.AddSingleton(_emailSender);
        services.Configure<AppUrlOptions>(options => options.Applications["MVC"].RootUrl = "https://app.test");
        services.Replace(ServiceDescriptor.Transient<IAccountEmailer, ReturnUrlRemovingAccountEmailer>());
    }

    [Fact]
    public async Task SendPasswordResetLinkAsync_Should_Send_The_Mail_When_NormalizeReturnUrl_Returns_Null()
    {
        var user = new IdentityUser(Guid.NewGuid(), "john", "john@abp.io");

        await GetRequiredService<IAccountEmailer>().SendPasswordResetLinkAsync(user, "reset token", "MVC", "/home", null);

        await _emailSender.Received(1).SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Is<string>(x => x.Contains("&amp;returnUrl=\"")), Arg.Any<bool>(), Arg.Any<AdditionalEmailSendingArgs>());
    }

    [DisableConventionalRegistration]
    private class ReturnUrlRemovingAccountEmailer : AccountEmailer
    {
        public ReturnUrlRemovingAccountEmailer(
            IEmailSender emailSender,
            ITemplateRenderer templateRenderer,
            IStringLocalizer<AccountResource> stringLocalizer,
            IAppUrlProvider appUrlProvider,
            ICurrentTenant currentTenant)
            : base(emailSender, templateRenderer, stringLocalizer, appUrlProvider, currentTenant)
        {
        }

        protected override string NormalizeReturnUrl(string returnUrl)
        {
            return null;
        }
    }
}
