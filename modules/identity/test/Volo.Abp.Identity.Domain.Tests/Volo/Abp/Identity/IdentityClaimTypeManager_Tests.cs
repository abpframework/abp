using System;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Uow;
using Xunit;

namespace Volo.Abp.Identity;

public class IdentityClaimTypeManager_Tests : AbpIdentityDomainTestBase
{
    private readonly IIdentityClaimTypeRepository _identityClaimTypeRepository;
    private readonly IdentityClaimTypeManager _claimTypeManager;
    private readonly IdentityTestData _testData;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public IdentityClaimTypeManager_Tests()
    {
        _identityClaimTypeRepository = GetRequiredService<IIdentityClaimTypeRepository>();
        _claimTypeManager = GetRequiredService<IdentityClaimTypeManager>();
        _testData = GetRequiredService<IdentityTestData>();
        _unitOfWorkManager = GetRequiredService<IUnitOfWorkManager>();
    }

    [Fact]
    public async Task CreateAsync()
    {
        var claimType = await _claimTypeManager.CreateAsync(new IdentityClaimType(Guid.NewGuid(), "Phone", false,
            false, null,
            null, null, IdentityClaimValueType.String));

        claimType.ShouldNotBeNull();
        claimType.Name.ShouldBe("Phone");
    }

    [Fact]
    public async Task Create_Name_Exist_Should_Exception()
    {
        await Assert.ThrowsAnyAsync<BusinessException>(async () => await _claimTypeManager.CreateAsync(
            new IdentityClaimType(
                Guid.NewGuid(), "Age")));
    }

    [Fact]
    public async Task Create_Name_Exist_In_The_Same_Unit_Of_Work_Should_Exception()
    {
        using (var uow = _unitOfWorkManager.Begin())
        {
            await _claimTypeManager.CreateAsync(new IdentityClaimType(Guid.NewGuid(), "Phone"));

            await Assert.ThrowsAnyAsync<BusinessException>(async () => await _claimTypeManager.CreateAsync(
                new IdentityClaimType(
                    Guid.NewGuid(), "Phone")));

            await uow.CompleteAsync();
        }
    }

    [Fact]
    public async Task UpdateAsync()
    {
        var ageClaim = await _identityClaimTypeRepository.FindAsync(_testData.AgeClaimId);
        ageClaim.ShouldNotBeNull();
        ageClaim.Description = "this is age";

        var updatedAgeClaimType = await _claimTypeManager.UpdateAsync(ageClaim);
        updatedAgeClaimType.ShouldNotBeNull();
        updatedAgeClaimType.Description.ShouldBe("this is age");
    }


    [Fact]
    public async Task Update_Name_Exist_Should_Exception()
    {
        await Assert.ThrowsAnyAsync<BusinessException>(async () => await _claimTypeManager.UpdateAsync(
            new IdentityClaimType(
                Guid.NewGuid(), "Age")));
    }


    [Fact]
    public async Task Static_IdentityClaimType_Cant_Not_Update()
    {
        var phoneClaim = new IdentityClaimType(Guid.NewGuid(), "Phone", true, true);
        await _identityClaimTypeRepository.InsertAsync(phoneClaim);

        await Assert.ThrowsAnyAsync<BusinessException>(async () => await _claimTypeManager.UpdateAsync(phoneClaim));
    }
}
