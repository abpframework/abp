namespace Volo.Abp.Identity;

public static class IdentityErrorCodes
{
    public const string UserSelfDeletion = "Volo.Abp.Identity:010001";
    public const string MaxAllowedOuMembership = "Volo.Abp.Identity:010002";
    public const string ExternalUserPasswordChange = "Volo.Abp.Identity:010003";
    public const string DuplicateOrganizationUnitDisplayName = "Volo.Abp.Identity:010004";
    public const string StaticRoleRenaming = "Volo.Abp.Identity:010005";
    public const string StaticRoleDeletion = "Volo.Abp.Identity:010006";
    public const string UsersCanNotChangeTwoFactor = "Volo.Abp.Identity:010007";
    public const string CanNotChangeTwoFactor = "Volo.Abp.Identity:010008";
    public const string YouCannotDelegateYourself = "Volo.Abp.Identity:010009";
    public const string OrganizationUnitParentTenantMismatch = "Volo.Abp.Identity:010010";
    public const string ClaimNameExist = "Volo.Abp.Identity:010021";
    public const string CanNotUpdateStaticClaimType = "Volo.Abp.Identity:010022";
    public const string CanNotDeleteStaticClaimType = "Volo.Abp.Identity:010023";
    public const string UserContextRequiredForRoleAssignment = "Volo.Abp.Identity:010024";
    public const string UserContextRequiredForUserAndRoleManagement = "Volo.Abp.Identity:010025";
    public const string CanNotManageUser = "Volo.Abp.Identity:010026";
    public const string CanNotChangeDefaultOfRoleYouDoNotHave = "Volo.Abp.Identity:010027";
    public const string CanNotMoveUsersOfRoleYouDoNotHave = "Volo.Abp.Identity:010028";
}
