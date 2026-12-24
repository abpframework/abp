using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Data;
using Volo.Abp.ObjectExtending;
using Volo.Abp.Roles;
using Volo.Abp.Security.Claims;
using Volo.Abp.Users;

namespace Volo.Abp.Identity;

public class IdentityUserAppService : IdentityAppServiceBase, IIdentityUserAppService
{
    private static readonly string[] SortingFields =
    {
        nameof(IdentityUser.Id),
        nameof(IdentityUser.TenantId),
        nameof(IdentityUser.UserName),
        nameof(IdentityUser.NormalizedUserName),
        nameof(IdentityUser.Name),
        nameof(IdentityUser.Surname),
        nameof(IdentityUser.Email),
        nameof(IdentityUser.NormalizedEmail),
        nameof(IdentityUser.EmailConfirmed),
        nameof(IdentityUser.PhoneNumber),
        nameof(IdentityUser.PhoneNumberConfirmed),
        nameof(IdentityUser.IsActive),
        nameof(IdentityUser.LockoutEnabled),
        nameof(IdentityUser.LockoutEnd),
        nameof(IdentityUser.AccessFailedCount),
        nameof(IdentityUser.LastPasswordChangeTime),
        nameof(IdentityUser.ConcurrencyStamp),
        nameof(IdentityUser.EntityVersion),
        nameof(IdentityUser.CreationTime),
        nameof(IdentityUser.CreatorId),
        nameof(IdentityUser.LastModificationTime),
        nameof(IdentityUser.LastModifierId)
    };

    protected IdentityUserManager UserManager { get; }
    protected IIdentityUserRepository UserRepository { get; }
    protected IIdentityRoleRepository RoleRepository { get; }
    protected IOptions<IdentityOptions> IdentityOptions { get; }
    protected IPermissionChecker PermissionChecker { get; }
    protected IPermissionDefinitionManager PermissionDefinitionManager { get; }
    protected ICurrentPrincipalAccessor CurrentPrincipalAccessor { get; }
    public IdentityUserAppService(
        IdentityUserManager userManager,
        IIdentityUserRepository userRepository,
        IIdentityRoleRepository roleRepository,
        IOptions<IdentityOptions> identityOptions,
        IPermissionChecker permissionChecker,
        IPermissionDefinitionManager permissionDefinitionManager,
        ICurrentPrincipalAccessor currentPrincipalAccessor)
    {
        UserManager = userManager;
        UserRepository = userRepository;
        RoleRepository = roleRepository;
        IdentityOptions = identityOptions;
        PermissionChecker = permissionChecker;
        PermissionDefinitionManager = permissionDefinitionManager;
        CurrentPrincipalAccessor = currentPrincipalAccessor;
    }

    //TODO: [Authorize(IdentityPermissions.Users.Default)] should go the IdentityUserAppService class.
    [Authorize(IdentityPermissions.Users.Default)]
    public virtual async Task<IdentityUserDto> GetAsync(Guid id)
    {
        return ObjectMapper.Map<IdentityUser, IdentityUserDto>(
            await UserManager.GetByIdAsync(id)
        );
    }

    [Authorize(IdentityPermissions.Users.Default)]
    public virtual async Task<PagedResultDto<IdentityUserDto>> GetListAsync(GetIdentityUsersInput input)
    {
        CheckSorting(input.Sorting, SortingFields);

        var count = await UserRepository.GetCountAsync(input.Filter);
        var list = await UserRepository.GetListAsync(input.Sorting, input.MaxResultCount, input.SkipCount, input.Filter);

        return new PagedResultDto<IdentityUserDto>(
            count,
            ObjectMapper.Map<List<IdentityUser>, List<IdentityUserDto>>(list)
        );
    }

    [Authorize(IdentityPermissions.Users.Default)]
    public virtual async Task<ListResultDto<IdentityRoleDto>> GetRolesAsync(Guid id)
    {
        //TODO: Should also include roles of the related OUs.

        var roles = (await UserRepository.GetRolesAsync(id)).OrderBy(x => x.Name).ToList();

        return new ListResultDto<IdentityRoleDto>(
            ObjectMapper.Map<List<IdentityRole>, List<IdentityRoleDto>>(roles)
        );
    }

    [Authorize(IdentityPermissions.Users.Default)]
    public virtual async Task<ListResultDto<IdentityRoleDto>> GetAssignableRolesAsync()
    {
        List<IdentityRole> list;

        if (await HasAdminRoleAsync())
        {
            list = (await RoleRepository.GetListAsync()).OrderBy(x => x.Name).ToList();
        }
        else
        {
            var currentUserRoles = await UserManager.GetRolesAsync(await UserManager.GetByIdAsync(GetCurrentUserIdForRoleAssignment()));
            list = (await RoleRepository.GetListAsync(currentUserRoles)).OrderBy(x => x.Name).ToList();
        }

        return new ListResultDto<IdentityRoleDto>(ObjectMapper.Map<List<IdentityRole>, List<IdentityRoleDto>>(list));
    }

    [Authorize(IdentityPermissions.Users.Create)]
    public virtual async Task<IdentityUserDto> CreateAsync(IdentityUserCreateDto input)
    {
        await IdentityOptions.SetAsync();

        var user = new IdentityUser(
            GuidGenerator.Create(),
            input.UserName,
            input.Email,
            CurrentTenant.Id
        );

        input.MapExtraPropertiesTo(user);

        (await UserManager.CreateAsync(user, input.Password)).CheckErrors();
        await UpdateUserByInput(user, input);
        (await UserManager.UpdateAsync(user)).CheckErrors();

        await CurrentUnitOfWork.SaveChangesAsync();

        return ObjectMapper.Map<IdentityUser, IdentityUserDto>(user);
    }

    [Authorize(IdentityPermissions.Users.Update)]
    public virtual async Task<IdentityUserDto> UpdateAsync(Guid id, IdentityUserUpdateDto input)
    {
        await IdentityOptions.SetAsync();

        var user = await UserManager.GetByIdAsync(id);
        if (HasAccountChanges(user, input))
        {
            await CheckCanManageUserAsync(user);
        }

        user.SetConcurrencyStampIfNotNull(input.ConcurrencyStamp);

        // Setting the user name also changes the security stamp, which signs the user out.
        if (!string.Equals(user.UserName, input.UserName, StringComparison.Ordinal))
        {
            (await UserManager.SetUserNameAsync(user, input.UserName)).CheckErrors();
        }

        await UpdateUserByInput(user, input);
        input.MapExtraPropertiesTo(user);

        (await UserManager.UpdateAsync(user)).CheckErrors();

        if (!input.Password.IsNullOrEmpty())
        {
            (await UserManager.RemovePasswordAsync(user)).CheckErrors();
            (await UserManager.AddPasswordAsync(user, input.Password)).CheckErrors();
        }

        await CurrentUnitOfWork.SaveChangesAsync();

        return ObjectMapper.Map<IdentityUser, IdentityUserDto>(user);
    }

    [Authorize(IdentityPermissions.Users.Delete)]
    public virtual async Task DeleteAsync(Guid id)
    {
        if (CurrentUser.Id == id)
        {
            throw new BusinessException(code: IdentityErrorCodes.UserSelfDeletion);
        }

        var user = await UserManager.FindByIdAsync(id.ToString());
        if (user == null)
        {
            return;
        }

        await CheckCanManageUserAsync(user);

        (await UserManager.DeleteAsync(user)).CheckErrors();
    }

    [Authorize(IdentityPermissions.Users.Update)]
    public virtual async Task UpdateRolesAsync(Guid id, IdentityUserUpdateRolesDto input)
    {
        await IdentityOptions.SetAsync();
        var user = await UserManager.GetByIdAsync(id);

        var effectiveRoles = await FilterRolesByCurrentUserAsync(user, input.RoleNames);
        (await UserManager.SetRolesAsync(user, effectiveRoles)).CheckErrors();
        await UserRepository.UpdateAsync(user);
    }

    [Authorize(IdentityPermissions.Users.Default)]
    public virtual async Task<IdentityUserDto> FindByUsernameAsync(string userName)
    {
        return ObjectMapper.Map<IdentityUser, IdentityUserDto>(
            await UserManager.FindByNameAsync(userName)
        );
    }

    [Authorize(IdentityPermissions.Users.Default)]
    public virtual async Task<IdentityUserDto> FindByEmailAsync(string email)
    {
        return ObjectMapper.Map<IdentityUser, IdentityUserDto>(
            await UserManager.FindByEmailAsync(email)
        );
    }

    [Authorize(IdentityPermissions.Users.Default)]
    public virtual async Task<IdentityUserDto> FindByIdAsync(Guid id)
    {
        return ObjectMapper.Map<IdentityUser, IdentityUserDto>(
            await UserManager.FindByIdAsync(id.ToString())
        );
    }

    protected virtual async Task UpdateUserByInput(IdentityUser user, IdentityUserCreateOrUpdateDtoBase input)
    {
        if (!string.Equals(user.Email, input.Email, StringComparison.InvariantCultureIgnoreCase))
        {
            (await UserManager.SetEmailAsync(user, input.Email)).CheckErrors();
        }

        if (!string.Equals(user.PhoneNumber, input.PhoneNumber, StringComparison.InvariantCultureIgnoreCase))
        {
            (await UserManager.SetPhoneNumberAsync(user, input.PhoneNumber)).CheckErrors();
        }

        (await UserManager.SetLockoutEnabledAsync(user, input.LockoutEnabled)).CheckErrors();

        if (user.Id != CurrentUser.Id)
        {
            user.SetIsActive(input.IsActive);
        }

        user.Name = input.Name?.Trim();
        user.Surname = input.Surname?.Trim();
        (await UserManager.UpdateAsync(user)).CheckErrors();
        if (input.RoleNames != null && await PermissionChecker.IsGrantedAsync(IdentityPermissions.Users.ManageRoles))
        {
            var effectiveRoles = await FilterRolesByCurrentUserAsync(user, input.RoleNames);
            (await UserManager.SetRolesAsync(user, effectiveRoles)).CheckErrors();
        }
    }

    protected virtual async Task<string[]> FilterRolesByCurrentUserAsync(IdentityUser user, string[] inputRoleNames)
    {
        if (await HasAdminRoleAsync())
        {
            return (inputRoleNames ?? Array.Empty<string>())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        var targetCurrentRoleSet = (await UserManager.GetRolesAsync(user)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var operatorUser = await UserManager.GetByIdAsync(GetCurrentUserIdForRoleAssignment());
        var operatorOwnRoleSet = (await UserManager.GetRolesAsync(operatorUser)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var inputRoleNameSet = new HashSet<string>(inputRoleNames ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        var keepUnmanageableRoles = targetCurrentRoleSet.Except(operatorOwnRoleSet, StringComparer.OrdinalIgnoreCase);

        var desiredManageableRoles = inputRoleNameSet.Intersect(operatorOwnRoleSet, StringComparer.OrdinalIgnoreCase);

        return keepUnmanageableRoles
            .Concat(desiredManageableRoles)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>
    /// Checks the changes that give control over the account, such as its sign-in data and state.
    /// Changing only the profile, such as the name, doesn't need the target check.
    /// </summary>
    protected virtual bool HasAccountChanges(IdentityUser user, IdentityUserUpdateDto input)
    {
        return !string.Equals(user.UserName, input.UserName, StringComparison.Ordinal) ||
               !string.Equals(user.Email, input.Email, StringComparison.InvariantCultureIgnoreCase) ||
               !string.Equals(user.PhoneNumber, input.PhoneNumber, StringComparison.InvariantCultureIgnoreCase) ||
               user.LockoutEnabled != input.LockoutEnabled ||
               (user.Id != CurrentUser.Id && user.IsActive != input.IsActive) ||
               !input.Password.IsNullOrEmpty();
    }

    /// <summary>
    /// A non-admin user can manage another user only if that user isn't an admin and all of its
    /// permissions are also granted to the current user, so managing it can't give more permissions.
    /// </summary>
    protected virtual async Task CheckCanManageUserAsync(IdentityUser user)
    {
        if (!CurrentUser.Id.HasValue)
        {
            throw new BusinessException(IdentityErrorCodes.UserContextRequiredForUserAndRoleManagement);
        }

        if (CurrentUser.Id == user.Id)
        {
            return;
        }

        var operatorUser = await UserManager.FindByIdAsync(CurrentUser.Id.Value.ToString());
        if (operatorUser == null)
        {
            throw new BusinessException(IdentityErrorCodes.UserContextRequiredForUserAndRoleManagement);
        }

        var operatorRoles = await UserManager.GetRolesAsync(operatorUser);
        if (operatorRoles.Contains(AbpRoleConsts.AdminRoleName, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        var targetRoles = await UserManager.GetRolesAsync(user);
        if (targetRoles.Contains(AbpRoleConsts.AdminRoleName, StringComparer.OrdinalIgnoreCase) ||
            !await HasAllPermissionsOfAsync(operatorUser, operatorRoles, user, targetRoles))
        {
            throw new BusinessException(IdentityErrorCodes.CanNotManageUser);
        }
    }

    protected virtual async Task<bool> HasAllPermissionsOfAsync(
        IdentityUser operatorUser,
        IList<string> operatorRoles,
        IdentityUser targetUser,
        IList<string> targetRoles)
    {
        var permissionNames = (await PermissionDefinitionManager.GetPermissionsAsync())
            .Select(p => p.Name)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var targetPermissions = await GetGrantedPermissionsAsync(targetUser, targetRoles, permissionNames);
        if (targetPermissions.Length == 0)
        {
            return true;
        }

        var operatorPermissions = await GetGrantedPermissionsAsync(operatorUser, operatorRoles, targetPermissions);
        return operatorPermissions.Length == targetPermissions.Length;
    }

    protected virtual async Task<string[]> GetGrantedPermissionsAsync(IdentityUser user, IList<string> roles, string[] permissionNames)
    {
        if (permissionNames.Length == 0)
        {
            return Array.Empty<string>();
        }

        var claims = new List<Claim> { new Claim(AbpClaimTypes.UserId, user.Id.ToString()) };
        if (user.TenantId.HasValue)
        {
            claims.Add(new Claim(AbpClaimTypes.TenantId, user.TenantId.Value.ToString()));
        }
        claims.AddRange(roles.Select(role => new Claim(AbpClaimTypes.Role, role)));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "IdentityUserManagement", AbpClaimTypes.UserName, AbpClaimTypes.Role));

        // Some permission state checkers use the current principal instead of the given one.
        using (CurrentPrincipalAccessor.Change(principal))
        {
            var result = await PermissionChecker.IsGrantedAsync(principal, permissionNames);
            return result.Result
                .Where(x => x.Value == PermissionGrantResult.Granted)
                .Select(x => x.Key)
                .ToArray();
        }
    }

    protected virtual async Task<bool> HasAdminRoleAsync()
    {
        if (!CurrentUser.Id.HasValue)
        {
            return false;
        }

        // Use the stored roles, the roles in the current principal may be outdated.
        var currentUser = await UserManager.FindByIdAsync(CurrentUser.Id.Value.ToString());
        return currentUser != null &&
               (await UserManager.GetRolesAsync(currentUser)).Contains(AbpRoleConsts.AdminRoleName, StringComparer.OrdinalIgnoreCase);
    }

    protected virtual Guid GetCurrentUserIdForRoleAssignment()
    {
        if (!CurrentUser.Id.HasValue)
        {
            throw new BusinessException(IdentityErrorCodes.UserContextRequiredForRoleAssignment);
        }

        return CurrentUser.Id.Value;
    }
}
