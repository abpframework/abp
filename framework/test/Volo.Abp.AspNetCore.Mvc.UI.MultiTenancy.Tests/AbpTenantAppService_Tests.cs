using System;
using System.Threading.Tasks;
using NSubstitute;
using Pages.Abp.MultiTenancy;
using Shouldly;
using Volo.Abp.MultiTenancy;
using Xunit;

namespace Volo.Abp.AspNetCore.Mvc.UI.MultiTenancy;

public class AbpTenantAppService_Tests
{
    private readonly ITenantStore _store = Substitute.For<ITenantStore>();
    private readonly ITenantNormalizer _normalizer = Substitute.For<ITenantNormalizer>();

    [Fact]
    public async Task Should_Not_Normalize_Or_Look_Up_Overlong_Names()
    {
        var result = await new AbpTenantAppService(_store, _normalizer)
            .FindTenantByNameAsync(new string('a', TenantConfigurationProvider.MaxTenantNameLength + 1));

        result.Success.ShouldBeFalse();
        _normalizer.DidNotReceiveWithAnyArgs().NormalizeName(default);
    }

    [Fact]
    public async Task Should_Find_A_Tenant_By_Name()
    {
        var tenant = new TenantConfiguration(Guid.NewGuid(), "acme", "ACME");
        _normalizer.NormalizeName("acme").Returns("ACME");
        _store.FindAsync("ACME").Returns(tenant);

        var result = await new AbpTenantAppService(_store, _normalizer).FindTenantByNameAsync("acme");

        result.Success.ShouldBeTrue();
        result.TenantId.ShouldBe(tenant.Id);
    }
}
