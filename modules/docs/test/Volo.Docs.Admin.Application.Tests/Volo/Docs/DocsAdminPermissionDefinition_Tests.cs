using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.MultiTenancy;
using Volo.Docs.Admin;
using Xunit;

namespace Volo.Docs
{
    public class DocsAdminPermissionDefinition_Tests : DocsAdminApplicationTestBase
    {
        [Fact]
        public async Task Docs_Admin_Permissions_Should_Be_Host_Only()
        {
            var permissionDefinitionManager = GetRequiredService<IPermissionDefinitionManager>();
            var group = (await permissionDefinitionManager.GetGroupsAsync())
                .Single(g => g.Name == DocsAdminPermissions.GroupName);

            var permissions = group.GetPermissionsWithChildren();

            permissions.Select(p => p.Name).ShouldBe(new[]
            {
                DocsAdminPermissions.Projects.Default,
                DocsAdminPermissions.Projects.Update,
                DocsAdminPermissions.Projects.Delete,
                DocsAdminPermissions.Projects.Create,
                DocsAdminPermissions.Projects.ManagePdfFiles,
                DocsAdminPermissions.Documents.Default
            }, ignoreOrder: true);

            permissions.ShouldAllBe(p => p.MultiTenancySide == MultiTenancySides.Host);
        }
    }
}
