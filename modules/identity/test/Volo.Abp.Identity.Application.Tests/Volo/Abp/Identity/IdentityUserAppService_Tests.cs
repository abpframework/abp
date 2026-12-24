using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Data;
using Volo.Abp.PermissionManagement;
using Volo.Abp.PermissionManagement.Identity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Validation;
using Xunit;

namespace Volo.Abp.Identity;

public class IdentityUserAppService_Tests : AbpIdentityApplicationTestBase
{
    private readonly IIdentityUserAppService _userAppService;
    private readonly IIdentityUserRepository _userRepository;
    private readonly IPermissionManager _permissionManager;
    private readonly UserPermissionManagementProvider _userPermissionManagementProvider;
    private readonly IdentityTestData _testData;
    private readonly ICurrentPrincipalAccessor _currentPrincipalAccessor;

    public IdentityUserAppService_Tests()
    {
        _userAppService = GetRequiredService<IIdentityUserAppService>();
        _userRepository = GetRequiredService<IIdentityUserRepository>();
        _permissionManager = GetRequiredService<IPermissionManager>();
        _userPermissionManagementProvider = GetRequiredService<UserPermissionManagementProvider>();
        _testData = GetRequiredService<IdentityTestData>();
        _currentPrincipalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
    }

    [Fact]
    public async Task GetAsync()
    {
        //Arrange

        var johnNash = GetUser("john.nash");

        //Act

        var result = await _userAppService.GetAsync(johnNash.Id);

        //Assert

        result.Id.ShouldBe(johnNash.Id);
        result.UserName.ShouldBe(johnNash.UserName);
        result.Email.ShouldBe(johnNash.Email);
        result.LockoutEnabled.ShouldBe(johnNash.LockoutEnabled);
        result.PhoneNumber.ShouldBe(johnNash.PhoneNumber);
    }

    [Theory]
    [InlineData("PasswordHash")]
    [InlineData("passwordhash desc")]
    [InlineData("SecurityStamp")]
    [InlineData("Tokens.Count")]
    [InlineData("UserName, PasswordHash desc")]
    [InlineData("UserName desc desc")]
    public async Task GetListAsync_And_SearchAsync_Should_Reject_Sorting_By_Fields_Absent_From_The_Response(string sorting)
    {
        await Should.ThrowAsync<AbpValidationException>(() =>
            _userAppService.GetListAsync(new GetIdentityUsersInput { Sorting = sorting }));

        await Should.ThrowAsync<AbpValidationException>(() =>
            GetRequiredService<IIdentityUserLookupAppService>().SearchAsync(new UserLookupSearchInputDto { Sorting = sorting }));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("userName asc")]
    [InlineData("email DESC, creationTime descending")]
    [InlineData("phoneNumber,name , Surname desc")]
    public async Task GetListAsync_And_SearchAsync_Should_Accept_Sorting_By_Returned_Fields(string sorting)
    {
        (await _userAppService.GetListAsync(new GetIdentityUsersInput { Sorting = sorting })).Items.ShouldNotBeEmpty();
        (await GetRequiredService<IIdentityUserLookupAppService>().SearchAsync(new UserLookupSearchInputDto { Sorting = sorting })).Items.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task FindByIdAsync_Should_Return_User_When_Exists()
    {
        var johnNash = GetUser("john.nash");

        var result = await _userAppService.FindByIdAsync(johnNash.Id);

        result.ShouldNotBeNull();
        result.Id.ShouldBe(johnNash.Id);
        result.UserName.ShouldBe(johnNash.UserName);
    }

    [Fact]
    public async Task FindByIdAsync_Should_Return_Null_When_User_Does_Not_Exist()
    {
        var result = await _userAppService.FindByIdAsync(Guid.NewGuid());

        result.ShouldBeNull();
    }

    [Fact]
    public async Task FindByIdAsync_Should_Return_Null_When_User_Is_Soft_Deleted()
    {
        var johnNash = GetUser("john.nash");
        await _userAppService.DeleteAsync(johnNash.Id);

        var result = await _userAppService.FindByIdAsync(johnNash.Id);

        result.ShouldBeNull();
    }

    [Fact]
    public async Task GetListAsync()
    {
        //Act

        var result = await _userAppService.GetListAsync(new GetIdentityUsersInput());

        //Assert

        result.TotalCount.ShouldBeGreaterThan(0);
        result.Items.Count.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task CreateAsync()
    {
        //Arrange

        var input = new IdentityUserCreateDto
        {
            UserName = Guid.NewGuid().ToString(),
            Email = CreateRandomEmail(),
            LockoutEnabled = true,
            PhoneNumber = CreateRandomPhoneNumber(),
            Password = "123qwE4r*",
            RoleNames = new[] { "moderator" }
        };

        //Act

        var result = await _userAppService.CreateAsync(input);

        //Assert

        result.Id.ShouldNotBe(Guid.Empty);
        result.UserName.ShouldBe(input.UserName);
        result.Email.ShouldBe(input.Email);
        result.LockoutEnabled.ShouldBe(input.LockoutEnabled);
        result.PhoneNumber.ShouldBe(input.PhoneNumber);

        var user = await _userRepository.GetAsync(result.Id);
        user.Id.ShouldBe(result.Id);
        user.UserName.ShouldBe(input.UserName);
        user.Email.ShouldBe(input.Email);
        user.LockoutEnabled.ShouldBe(input.LockoutEnabled);
        user.PhoneNumber.ShouldBe(input.PhoneNumber);
    }

    [Fact]
    public async Task UpdateAsync()
    {
        //Arrange

        var johnNash = GetUser("john.nash");

        var input = new IdentityUserUpdateDto
        {
            UserName = johnNash.UserName,
            LockoutEnabled = true,
            PhoneNumber = CreateRandomPhoneNumber(),
            Password = "123qwe4R*",
            Email = CreateRandomEmail(),
            RoleNames = new[] { "admin", "moderator" },
            ConcurrencyStamp = johnNash.ConcurrencyStamp,
            Surname = johnNash.Surname,
            Name = johnNash.Name
        };

        //Act

        var result = await _userAppService.UpdateAsync(johnNash.Id, input);

        //Assert

        result.Id.ShouldBe(johnNash.Id);
        result.UserName.ShouldBe(input.UserName);
        result.Email.ShouldBe(input.Email);
        result.LockoutEnabled.ShouldBe(input.LockoutEnabled);
        result.PhoneNumber.ShouldBe(input.PhoneNumber);

        var user = await _userRepository.GetAsync(result.Id);
        user.Id.ShouldBe(result.Id);
        user.UserName.ShouldBe(input.UserName);
        user.Email.ShouldBe(input.Email);
        user.LockoutEnabled.ShouldBe(input.LockoutEnabled);
        user.PhoneNumber.ShouldBe(input.PhoneNumber);
        user.Roles.Count.ShouldBe(2);
    }


    [Fact]
    public async Task UpdateAsync_Concurrency_Exception()
    {
        //Get user
        var johnNash = await _userAppService.GetAsync(_testData.UserJohnId);

        //Act

        var input = new IdentityUserUpdateDto
        {
            Name = "John-updated",
            Surname = "Nash-updated",
            UserName = johnNash.UserName,
            LockoutEnabled = true,
            PhoneNumber = CreateRandomPhoneNumber(),
            Email = CreateRandomEmail(),
            RoleNames = new[] { "admin", "moderator" },
            ConcurrencyStamp = johnNash.ConcurrencyStamp
        };

        await _userAppService.UpdateAsync(johnNash.Id, input);

        //Second update with same input will throw exception because the entity has been modified
        (await Assert.ThrowsAsync<AbpIdentityResultException>(async () =>
        {
            await _userAppService.UpdateAsync(johnNash.Id, input);
        })).Message.ShouldContain("Optimistic concurrency check has been failed. The entity you're working on has modified by another user. Please discard your changes and try again.");
    }

    [Fact]
    public async Task DeleteAsync()
    {
        //Arrange

        var johnNash = GetUser("john.nash");

        //Act

        await _userAppService.DeleteAsync(johnNash.Id);

        //Assert

        FindUser("john.nash").ShouldBeNull();
    }

    [Fact]
    public async Task User_Permissions_Should_Deleted_If_User_Deleted()
    {
        var johnNash = GetUser("john.nash");

        (await _userPermissionManagementProvider.CheckAsync(IdentityPermissions.Users.Create, UserPermissionValueProvider.ProviderName, johnNash.Id.ToString())).IsGranted.ShouldBeFalse();
        await _permissionManager.SetForUserAsync(johnNash.Id, IdentityPermissions.Users.Create, true);
        (await _userPermissionManagementProvider.CheckAsync(IdentityPermissions.Users.Create, UserPermissionValueProvider.ProviderName, johnNash.Id.ToString())).IsGranted.ShouldBeTrue();

        await _userAppService.DeleteAsync(johnNash.Id);
        (await _userPermissionManagementProvider.CheckAsync(IdentityPermissions.Users.Create, UserPermissionValueProvider.ProviderName, johnNash.Id.ToString())).IsGranted.ShouldBeFalse();
    }

    [Fact]
    public async Task GetRolesAsync()
    {
        //Arrange

        var johnNash = GetUser("john.nash");

        //Act

        var result = await _userAppService.GetRolesAsync(johnNash.Id);

        //Assert

        result.Items.Count.ShouldBe(3);
        result.Items.ShouldContain(r => r.Name == "moderator");
        result.Items.ShouldContain(r => r.Name == "supporter");
        result.Items.ShouldContain(r => r.Name == "manager");
    }

    [Fact]
    public async Task UpdateRolesAsync()
    {
        //Arrange

        var johnNash = GetUser("john.nash");

        //Act

        await _userAppService.UpdateRolesAsync(
            johnNash.Id,
            new IdentityUserUpdateRolesDto
            {
                RoleNames = new[] { "admin", "moderator" }
            }
        );

        //Assert

        var roleNames = await _userRepository.GetRoleNamesAsync(johnNash.Id);
        roleNames.Count.ShouldBe(3);
        roleNames.ShouldContain("admin");
        roleNames.ShouldContain("moderator");
        roleNames.ShouldContain("manager");
    }

    [Fact]
    public async Task UpdateRolesAsync_Should_Not_Assign_Roles_Operator_Does_Not_Have()
    {
        // neo only has "supporter" role
        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.UserId, _testData.UserNeoId.ToString())))
        {
            // Try to assign "admin" and "supporter" to david (who has no roles)
            await _userAppService.UpdateRolesAsync(
                _testData.UserDavidId,
                new IdentityUserUpdateRolesDto
                {
                    RoleNames = new[] { "admin", "supporter" }
                }
            );
        }

        // Only "supporter" should be assigned (admin filtered out since neo doesn't have it)
        var roleNames = await _userRepository.GetRoleNamesAsync(_testData.UserDavidId);
        roleNames.ShouldContain("supporter");
        roleNames.ShouldNotContain("admin");
    }

    [Fact]
    public async Task UpdateRolesAsync_Should_Preserve_Unmanageable_Roles()
    {
        // john.nash has direct roles: moderator, supporter
        // neo only has "supporter" role, so "moderator" is unmanageable for neo
        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.UserId, _testData.UserNeoId.ToString())))
        {
            await _userAppService.UpdateRolesAsync(
                _testData.UserJohnId,
                new IdentityUserUpdateRolesDto
                {
                    RoleNames = new[] { "supporter" }
                }
            );
        }

        // "moderator" should be preserved (unmanageable), "supporter" kept (in input)
        var roleNames = await _userRepository.GetRoleNamesAsync(_testData.UserJohnId);
        roleNames.ShouldContain("moderator");
        roleNames.ShouldContain("supporter");
    }

    [Fact]
    public async Task UpdateRolesAsync_Should_Only_Remove_Manageable_Roles()
    {
        // john.nash has direct roles: moderator, supporter
        // neo only has "supporter" role
        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.UserId, _testData.UserNeoId.ToString())))
        {
            // Input is empty - try to remove all roles
            await _userAppService.UpdateRolesAsync(
                _testData.UserJohnId,
                new IdentityUserUpdateRolesDto
                {
                    RoleNames = Array.Empty<string>()
                }
            );
        }

        // "moderator" should be preserved (neo can't manage it), "supporter" removed (neo has it and it's not in input)
        var roleNames = await _userRepository.GetRoleNamesAsync(_testData.UserJohnId);
        roleNames.ShouldContain("moderator");
        roleNames.ShouldNotContain("supporter");
    }

    [Fact]
    public async Task UpdateRolesAsync_Admin_Can_Assign_Any_Role()
    {
        // admin user can assign roles they do not have (e.g. "sale")
        using (_currentPrincipalAccessor.Change(new[]
               {
                   new Claim(AbpClaimTypes.UserId, _testData.UserAdminId.ToString()),
                   new Claim(AbpClaimTypes.Role, "admin")
               }))
        {
            await _userAppService.UpdateRolesAsync(
                _testData.UserDavidId,
                new IdentityUserUpdateRolesDto
                {
                    RoleNames = new[] { "sale" }
                }
            );
        }

        var roleNames = await _userRepository.GetRoleNamesAsync(_testData.UserDavidId);
        roleNames.ShouldContain("sale");
    }

    [Fact]
    public async Task UpdateRolesAsync_Self_Cannot_Add_New_Roles()
    {
        // neo only has "supporter", tries to add "admin" to self
        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.UserId, _testData.UserNeoId.ToString())))
        {
            await _userAppService.UpdateRolesAsync(
                _testData.UserNeoId,
                new IdentityUserUpdateRolesDto
                {
                    RoleNames = new[] { "supporter", "admin" }
                }
            );
        }

        // "admin" should not be added (neo doesn't have it), "supporter" kept
        var roleNames = await _userRepository.GetRoleNamesAsync(_testData.UserNeoId);
        roleNames.ShouldContain("supporter");
        roleNames.ShouldNotContain("admin");
    }

    [Fact]
    public async Task UpdateRolesAsync_Self_Can_Remove_Own_Roles()
    {
        // admin user has: admin, moderator, supporter, manager
        // Remove supporter and manager from self
        await _userAppService.UpdateRolesAsync(
            _testData.UserAdminId,
            new IdentityUserUpdateRolesDto
            {
                RoleNames = new[] { "admin", "moderator" }
            }
        );

        var roleNames = await _userRepository.GetRoleNamesAsync(_testData.UserAdminId);
        roleNames.ShouldContain("admin");
        roleNames.ShouldContain("moderator");
        roleNames.ShouldNotContain("supporter");
        roleNames.ShouldNotContain("manager");
    }

    [Fact]
    public async Task UpdateRolesAsync_Should_Throw_When_There_Is_No_Current_User()
    {
        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.ClientId, "test-client")))
        {
            var exception = await Assert.ThrowsAsync<BusinessException>(async () =>
            {
                await _userAppService.UpdateRolesAsync(
                    _testData.UserDavidId,
                    new IdentityUserUpdateRolesDto
                    {
                        RoleNames = new[] { "supporter" }
                    }
                );
            });

            exception.Code.ShouldBe(IdentityErrorCodes.UserContextRequiredForRoleAssignment);
        }

        var roleNames = await _userRepository.GetRoleNamesAsync(_testData.UserDavidId);
        roleNames.ShouldNotContain("supporter");
    }

    [Fact]
    public async Task CreateAsync_With_Roles_Should_Throw_When_There_Is_No_Current_User()
    {
        var input = new IdentityUserCreateDto
        {
            UserName = Guid.NewGuid().ToString(),
            Email = CreateRandomEmail(),
            Password = "123qwE4r*",
            RoleNames = new[] { "supporter" }
        };

        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.ClientId, "test-client")))
        {
            var exception = await Assert.ThrowsAsync<BusinessException>(async () =>
            {
                await _userAppService.CreateAsync(input);
            });

            exception.Code.ShouldBe(IdentityErrorCodes.UserContextRequiredForRoleAssignment);
        }
    }

    [Fact]
    public async Task GetAssignableRolesAsync_Should_Throw_When_There_Is_No_Current_User()
    {
        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.ClientId, "test-client")))
        {
            var exception = await Assert.ThrowsAsync<BusinessException>(async () =>
            {
                await _userAppService.GetAssignableRolesAsync();
            });

            exception.Code.ShouldBe(IdentityErrorCodes.UserContextRequiredForRoleAssignment);
        }
    }

    [Fact]
    public async Task UpdateAsync_Should_Not_Update_User_With_Roles_Operator_Does_Not_Have()
    {
        var admin = await _userRepository.GetAsync(_testData.UserAdminId);

        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.UserId, _testData.UserNeoId.ToString())))
        {
            var exception = await Assert.ThrowsAsync<BusinessException>(async () =>
            {
                await _userAppService.UpdateAsync(admin.Id, new IdentityUserUpdateDto
                {
                    UserName = admin.UserName,
                    Email = "changed@abp.io",
                    LockoutEnabled = admin.LockoutEnabled,
                    IsActive = true,
                    Password = "1q2w3E*_changed",
                    ConcurrencyStamp = admin.ConcurrencyStamp
                });
            });

            exception.Code.ShouldBe(IdentityErrorCodes.CanNotManageUser);
        }

        var updatedAdmin = await _userRepository.GetAsync(_testData.UserAdminId);
        updatedAdmin.Email.ShouldBe(admin.Email);
        updatedAdmin.PasswordHash.ShouldBe(admin.PasswordHash);
    }

    [Fact]
    public async Task UpdateAsync_Should_Update_User_With_Only_Roles_Operator_Has()
    {
        var john = await _userRepository.GetAsync(_testData.UserJohnId);

        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.UserId, _testData.UserNeoId.ToString())))
        {
            await _userAppService.UpdateAsync(john.Id, new IdentityUserUpdateDto
            {
                UserName = john.UserName,
                Email = john.Email,
                Name = "John Updated",
                LockoutEnabled = john.LockoutEnabled,
                IsActive = john.IsActive,
                ConcurrencyStamp = john.ConcurrencyStamp
            });
        }

        (await _userRepository.GetAsync(_testData.UserJohnId)).Name.ShouldBe("John Updated");
    }

    [Fact]
    public async Task UpdateAsync_Should_Throw_When_There_Is_No_Current_User()
    {
        var david = await _userRepository.GetAsync(_testData.UserDavidId);

        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.ClientId, "test-client")))
        {
            var exception = await Assert.ThrowsAsync<BusinessException>(async () =>
            {
                await _userAppService.UpdateAsync(david.Id, new IdentityUserUpdateDto
                {
                    UserName = david.UserName,
                    Email = david.Email,
                    Password = "1q2w3E*_changed",
                    LockoutEnabled = david.LockoutEnabled,
                    IsActive = david.IsActive,
                    ConcurrencyStamp = david.ConcurrencyStamp
                });
            });

            exception.Code.ShouldBe(IdentityErrorCodes.UserContextRequiredForUserAndRoleManagement);
        }
    }

    [Fact]
    public async Task UpdateRolesAsync_Should_Not_Treat_An_Admin_Role_Claim_As_Admin_When_The_User_Is_Not_Admin()
    {
        using (_currentPrincipalAccessor.Change(new[]
               {
                   new Claim(AbpClaimTypes.UserId, _testData.UserNeoId.ToString()),
                   new Claim(AbpClaimTypes.Role, "admin")
               }))
        {
            await _userAppService.UpdateRolesAsync(_testData.UserDavidId, new IdentityUserUpdateRolesDto { RoleNames = new[] { "admin" } });
        }

        (await _userAppService.GetRolesAsync(_testData.UserDavidId)).Items.ShouldNotContain(r => r.Name == "admin");
    }

    [Fact]
    public async Task Admin_Can_Change_The_Account_Of_Any_User()
    {
        var john = await _userRepository.GetAsync(_testData.UserJohnId);

        // The default test principal is the administrator user, who has the admin role.
        await _userAppService.UpdateAsync(john.Id, new IdentityUserUpdateDto
        {
            UserName = john.UserName,
            Email = "john.changed@abp.io",
            LockoutEnabled = john.LockoutEnabled,
            IsActive = john.IsActive,
            ConcurrencyStamp = john.ConcurrencyStamp
        });

        (await _userRepository.GetAsync(_testData.UserJohnId)).Email.ShouldBe("john.changed@abp.io");
    }

    [Fact]
    public async Task UpdateAsync_Should_Update_The_Profile_Of_A_User_The_Operator_Can_Not_Manage()
    {
        var admin = await _userRepository.GetAsync(_testData.UserAdminId);

        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.UserId, _testData.UserNeoId.ToString())))
        {
            await _userAppService.UpdateAsync(admin.Id, new IdentityUserUpdateDto
            {
                UserName = admin.UserName,
                Email = admin.Email,
                PhoneNumber = admin.PhoneNumber,
                Name = "Updated",
                LockoutEnabled = admin.LockoutEnabled,
                IsActive = admin.IsActive,
                ConcurrencyStamp = admin.ConcurrencyStamp
            });
        }

        var updated = await _userRepository.GetAsync(_testData.UserAdminId);
        updated.Name.ShouldBe("Updated");
        updated.SecurityStamp.ShouldBe(admin.SecurityStamp);
    }

    [Fact]
    public async Task DeleteAsync_Should_Not_Delete_User_With_Roles_Operator_Does_Not_Have()
    {
        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.UserId, _testData.UserNeoId.ToString())))
        {
            var exception = await Assert.ThrowsAsync<BusinessException>(async () =>
            {
                await _userAppService.DeleteAsync(_testData.UserAdminId);
            });

            exception.Code.ShouldBe(IdentityErrorCodes.CanNotManageUser);
        }

        (await _userRepository.FindAsync(_testData.UserAdminId)).ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteAsync_Should_Delete_User_With_Only_Roles_Operator_Has()
    {
        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.UserId, _testData.UserNeoId.ToString())))
        {
            await _userAppService.DeleteAsync(_testData.UserDavidId);
        }

        (await _userRepository.FindAsync(_testData.UserDavidId)).ShouldBeNull();
    }

    [Fact]
    public async Task DeleteAsync_Should_Throw_When_Current_User_Does_Not_Exist()
    {
        using (_currentPrincipalAccessor.Change(new Claim(AbpClaimTypes.UserId, Guid.NewGuid().ToString())))
        {
            var exception = await Assert.ThrowsAsync<BusinessException>(async () =>
            {
                await _userAppService.DeleteAsync(_testData.UserDavidId);
            });

            exception.Code.ShouldBe(IdentityErrorCodes.UserContextRequiredForUserAndRoleManagement);
        }

        (await _userRepository.FindAsync(_testData.UserDavidId)).ShouldNotBeNull();
    }

    private static string CreateRandomEmail()
    {
        return Guid.NewGuid().ToString("N").Left(16) + "@abp.io";
    }

    private static string CreateRandomPhoneNumber()
    {
        return RandomHelper.GetRandom(10000000, 100000000).ToString();
    }
}
