using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Data;
using Volo.Abp.ObjectExtending;
using Volo.Abp.Roles;

namespace Volo.Abp.Identity;

[Authorize(IdentityPermissions.Roles.Default)]
public class IdentityRoleAppService : IdentityAppServiceBase, IIdentityRoleAppService
{
    protected IdentityRoleManager RoleManager { get; }
    protected IIdentityRoleRepository RoleRepository { get; }
    protected IdentityUserManager UserManager { get; }

    public IdentityRoleAppService(
        IdentityRoleManager roleManager,
        IIdentityRoleRepository roleRepository,
        IdentityUserManager userManager)
    {
        RoleManager = roleManager;
        RoleRepository = roleRepository;
        UserManager = userManager;
    }

    public virtual async Task<IdentityRoleDto> GetAsync(Guid id)
    {
        return ObjectMapper.Map<IdentityRole, IdentityRoleDto>(
            await RoleManager.GetByIdAsync(id)
        );
    }

    public virtual async Task<ListResultDto<IdentityRoleDto>> GetAllListAsync()
    {
        var list = await RoleRepository.GetListAsync();
        return new ListResultDto<IdentityRoleDto>(
            ObjectMapper.Map<List<IdentityRole>, List<IdentityRoleDto>>(list)
        );
    }

    public virtual async Task<PagedResultDto<IdentityRoleDto>> GetListAsync(GetIdentityRolesInput input)
    {
        var list = await RoleRepository.GetListAsync(input.Sorting, input.MaxResultCount, input.SkipCount, input.Filter);
        var totalCount = await RoleRepository.GetCountAsync(input.Filter);

        return new PagedResultDto<IdentityRoleDto>(
            totalCount,
            ObjectMapper.Map<List<IdentityRole>, List<IdentityRoleDto>>(list)
            );
    }

    [Authorize(IdentityPermissions.Roles.Create)]
    public virtual async Task<IdentityRoleDto> CreateAsync(IdentityRoleCreateDto input)
    {
        var role = new IdentityRole(
            GuidGenerator.Create(),
            input.Name,
            CurrentTenant.Id
        )
        {
            IsDefault = input.IsDefault,
            IsPublic = input.IsPublic
        };

        input.MapExtraPropertiesTo(role);

        (await RoleManager.CreateAsync(role)).CheckErrors();
        await CurrentUnitOfWork.SaveChangesAsync();

        return ObjectMapper.Map<IdentityRole, IdentityRoleDto>(role);
    }

    [Authorize(IdentityPermissions.Roles.Update)]
    public virtual async Task<IdentityRoleDto> UpdateAsync(Guid id, IdentityRoleUpdateDto input)
    {
        var role = await RoleManager.GetByIdAsync(id);

        if (role.IsDefault != input.IsDefault)
        {
            await CheckCanChangeDefaultAsync(role);
        }

        role.SetConcurrencyStampIfNotNull(input.ConcurrencyStamp);

        if (role.Name != input.Name)
        {
            (await RoleManager.SetRoleNameAsync(role, input.Name)).CheckErrors();
        }

        role.IsDefault = input.IsDefault;
        role.IsPublic = input.IsPublic;

        input.MapExtraPropertiesTo(role);

        (await RoleManager.UpdateAsync(role)).CheckErrors();
        await CurrentUnitOfWork.SaveChangesAsync();

        return ObjectMapper.Map<IdentityRole, IdentityRoleDto>(role);
    }

    [Authorize(IdentityPermissions.Roles.Delete)]
    public virtual async Task DeleteAsync(Guid id)
    {
        var role = await RoleManager.FindByIdAsync(id.ToString());
        if (role == null)
        {
            return;
        }

        (await RoleManager.DeleteAsync(role)).CheckErrors();
    }

    protected virtual async Task CheckCanChangeDefaultAsync(IdentityRole role)
    {
        if (!CurrentUser.Id.HasValue)
        {
            throw new BusinessException(IdentityErrorCodes.UserContextRequiredForUserAndRoleManagement);
        }

        var operatorUser = await UserManager.FindByIdAsync(CurrentUser.Id.Value.ToString());
        if (operatorUser == null)
        {
            throw new BusinessException(IdentityErrorCodes.UserContextRequiredForUserAndRoleManagement);
        }

        var operatorRoles = await UserManager.GetRolesAsync(operatorUser);
        if (!operatorRoles.Contains(AbpRoleConsts.AdminRoleName, StringComparer.OrdinalIgnoreCase) &&
            !operatorRoles.Contains(role.Name, StringComparer.OrdinalIgnoreCase))
        {
            throw new BusinessException(IdentityErrorCodes.CanNotChangeDefaultOfRoleYouDoNotHave);
        }
    }
}
