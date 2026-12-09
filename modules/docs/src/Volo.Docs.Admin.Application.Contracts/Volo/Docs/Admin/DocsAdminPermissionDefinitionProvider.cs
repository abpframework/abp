using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Localization;
using Volo.Abp.MultiTenancy;
using Volo.Docs.Localization;

namespace Volo.Docs.Admin
{
    public class DocsAdminPermissionDefinitionProvider : PermissionDefinitionProvider
    {
        public override void Define(IPermissionDefinitionContext context)
        {
            var group = context.AddGroup(DocsAdminPermissions.GroupName, L("Permission:DocumentManagement"));

            var projects = group.AddPermission(DocsAdminPermissions.Projects.Default, L("Permission:Projects"), multiTenancySide: MultiTenancySides.Host);
            projects.AddChild(DocsAdminPermissions.Projects.Update, L("Permission:Edit"), multiTenancySide: MultiTenancySides.Host);
            projects.AddChild(DocsAdminPermissions.Projects.Delete, L("Permission:Delete"), multiTenancySide: MultiTenancySides.Host);
            projects.AddChild(DocsAdminPermissions.Projects.Create, L("Permission:Create"), multiTenancySide: MultiTenancySides.Host);
            projects.AddChild(DocsAdminPermissions.Projects.ManagePdfFiles, L("Permission:ManagePdfFiles"), multiTenancySide: MultiTenancySides.Host);

            group.AddPermission(DocsAdminPermissions.Documents.Default, L("Permission:Documents"), multiTenancySide: MultiTenancySides.Host);
        }

        private static LocalizableString L(string name)
        {
            return LocalizableString.Create<DocsResource>(name);
        }
    }
}
