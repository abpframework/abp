using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;
using Xunit;

namespace Volo.Abp.PermissionManagement;

public class PermissionDataSeeder_Tests : PermissionTestBase
{
    private readonly IPermissionDataSeeder _permissionDataSeeder;
    private readonly IPermissionGrantRepository _grantpermissionGrantRepository;
    private readonly ICurrentTenant _currentTenant;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public PermissionDataSeeder_Tests()
    {
        _permissionDataSeeder = GetRequiredService<IPermissionDataSeeder>();
        _grantpermissionGrantRepository = GetRequiredService<IPermissionGrantRepository>();
        _currentTenant = GetRequiredService<ICurrentTenant>();
        _unitOfWorkManager = GetRequiredService<IUnitOfWorkManager>();
    }

    [Fact]
    public async Task SeedAsync()
    {
        (await _grantpermissionGrantRepository.FindAsync("MyPermission1", "Test", "Test")).ShouldBeNull();
        (await _grantpermissionGrantRepository.FindAsync("MyPermission2", "Test", "Test")).ShouldBeNull();

        await _permissionDataSeeder.SeedAsync("Test", "Test", new List<string>()
            {
                "MyPermission1",
                "MyPermission2"
            });

        (await _grantpermissionGrantRepository.FindAsync("MyPermission1", "Test", "Test")).ShouldNotBeNull();
        (await _grantpermissionGrantRepository.FindAsync("MyPermission2", "Test", "Test")).ShouldNotBeNull();
    }

    [Fact]
    public async Task Seed_Twice_In_The_Same_Unit_Of_Work()
    {
        using (var uow = _unitOfWorkManager.Begin())
        {
            await _permissionDataSeeder.SeedAsync("Test", "Test", new List<string> { "MyPermission1" });
            await _permissionDataSeeder.SeedAsync("Test", "Test", new List<string> { "MyPermission1", "MyPermission2" });
            await uow.CompleteAsync();
        }

        var grants = await _grantpermissionGrantRepository.GetListAsync("Test", "Test");
        grants.Count(x => x.Name == "MyPermission1").ShouldBe(1);
        grants.Count(x => x.Name == "MyPermission2").ShouldBe(1);
    }

    [Fact]
    public async Task Seed_With_TenantId()
    {
        //Seed without tenant
        await _permissionDataSeeder.SeedAsync("Test", "Test", new List<string>()
            {
                "MyPermission1",
                "MyPermission2"
            });

        var tenantId = Guid.NewGuid();

        using (_currentTenant.Change(tenantId))
        {
            (await _grantpermissionGrantRepository.FindAsync("MyPermission1", "Test", "Test")).ShouldBeNull();
            (await _grantpermissionGrantRepository.FindAsync("MyPermission2", "Test", "Test")).ShouldBeNull();
        }

        await _permissionDataSeeder.SeedAsync("Test", "Test", new List<string>()
            {
                "MyPermission1",
                "MyPermission2"
            }, tenantId);

        using (_currentTenant.Change(tenantId))
        {
            (await _grantpermissionGrantRepository.FindAsync("MyPermission1", "Test", "Test")).ShouldNotBeNull();
            (await _grantpermissionGrantRepository.FindAsync("MyPermission2", "Test", "Test")).ShouldNotBeNull();
        }
    }
}
