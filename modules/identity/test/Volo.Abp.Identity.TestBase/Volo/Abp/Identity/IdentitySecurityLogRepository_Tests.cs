using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Modularity;
using Xunit;

namespace Volo.Abp.Identity;

public abstract class IdentitySecurityLogRepository_Tests<TStartupModule> : AbpIdentityTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    protected IIdentitySecurityLogRepository SecurityLogRepository { get; }
    protected IdentityTestData TestData { get; }

    protected IdentitySecurityLogRepository_Tests()
    {
        SecurityLogRepository = GetRequiredService<IIdentitySecurityLogRepository>();
        TestData = GetRequiredService<IdentityTestData>();
    }

    [Fact]
    public async Task GetListAsync()
    {
        var logs = await SecurityLogRepository.GetListAsync();
        logs.ShouldNotBeEmpty();
        logs.ShouldContain(x => x.ApplicationName == "Test-ApplicationName" && x.UserId == TestData.UserJohnId);
        logs.ShouldContain(x => x.ApplicationName == "Test-ApplicationName" && x.UserId == TestData.UserDavidId);
    }

    [Fact]
    public async Task GetCountAsync()
    {
        var count = await SecurityLogRepository.GetCountAsync();
        count.ShouldBe(2);
    }
}
