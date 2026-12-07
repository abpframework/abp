using System;
using System.Collections.Generic;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Volo.Abp.Auditing;

public class JsonAuditSerializer_Test : AbpAuditingTestBase
{
    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Configure<AbpAuditingOptions>(options =>
        {
            options.IgnoredTypes.Add(typeof(DateTime));
        });

        base.AfterAddApplication(services);
    }

    [Fact]
    public void Serialize_Test()
    {
        if (!Environment.GetEnvironmentVariable("GITHUB_ACTIONS").IsNullOrWhiteSpace())
        {
            //Github CI random failure.
            return;
        }

        var arguments = new Dictionary<string, object>
            {
                {"input", new InputDto {PersonData = "IdCard:123123"}},
                {"input2", new Input2Dto {UserName = "admin", Password = "1q2w3E*", Birthday = DateTime.Now}}
            };

        var str = GetRequiredService<JsonAuditSerializer>().Serialize(arguments);

        str.ShouldNotContain("IdCard");
        str.ShouldNotContain("1q2w3E*");
        str.ShouldNotContain("Birthday");

        str.ShouldContain("UserName");
        str.ShouldContain("admin");
    }

    [Fact]
    public void Should_Respect_Inherited_DisableAuditing()
    {
        var arguments = new Dictionary<string, object>
        {
            {"input", new DerivedInputDto {PersonData = "IdCard:123123", Extra = "extra-value"}},
            {"input2", new OverriddenPasswordDto {UserName = "admin", Password = "1q2w3E*"}}
        };

        var str = GetRequiredService<JsonAuditSerializer>().Serialize(arguments);

        str.ShouldNotContain("IdCard");
        str.ShouldNotContain("extra-value");
        str.ShouldNotContain("1q2w3E*");
        str.ShouldContain("admin");
    }

    [DisableAuditing]
    class InputDto
    {
        public string PersonData { get; set; }
    }

    class Input2Dto
    {
        public string UserName { get; set; }

        [DisableAuditing]
        public string Password { get; set; }

        public string PrivateEmail { get; set; }

        public DateTime Birthday { get; set; }
    }

    class DerivedInputDto : InputDto
    {
        public string Extra { get; set; }
    }

    class PasswordDto
    {
        public string UserName { get; set; }

        [DisableAuditing]
        public virtual string Password { get; set; }
    }

    class OverriddenPasswordDto : PasswordDto
    {
        public override string Password { get; set; }
    }
}
