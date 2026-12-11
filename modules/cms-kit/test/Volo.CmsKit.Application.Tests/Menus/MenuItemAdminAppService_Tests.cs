using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.CmsKit.Admin.Menus;
using Xunit;

namespace Volo.CmsKit.Menus;

public class MenuItemAdminAppService_Tests : CmsKitApplicationTestBase
{
    protected IMenuItemAdminAppService MenuAdminAppService { get; }
    protected CmsKitTestData TestData { get; }
    protected IMenuItemRepository MenuRepository { get; }

    public MenuItemAdminAppService_Tests()
    {
        MenuAdminAppService = GetRequiredService<IMenuItemAdminAppService>();
        TestData = GetRequiredService<CmsKitTestData>();
        MenuRepository = GetRequiredService<IMenuItemRepository>();
    }

    [Fact]
    public async Task GetAsync_ShouldWorkProperly_WithCorrectId()
    {
        var menu = await MenuAdminAppService.GetAsync(TestData.MenuItem_1_Id);

        menu.ShouldNotBeNull();
    }

    [Fact]
    public async Task GetAsync_PageTitleShouldBeCorrect_WithRelatedPage()
    {
        var menu = await MenuAdminAppService.GetAsync(TestData.MenuItem_4_With_Page_1_Id);

        menu.ShouldNotBeNull();
        menu.PageTitle.ShouldBe(TestData.Page_1_Title);
    }

    [Fact]
    public async Task GetListAsync_ShouldWorkProperly()
    {
        var result = await MenuAdminAppService.GetListAsync();

        result.ShouldNotBeNull();
        result.Items.ShouldNotBeEmpty();
        result.Items.Count.ShouldBe(6);
    }

    [Fact]
    public async Task CreateAsync_ShouldWorkProperly_WithOnlyName()
    {
        var name = "My Awesome Menu";
        var menu = await MenuAdminAppService.CreateAsync(new MenuItemCreateInput
        {
            DisplayName = name,
        });

        menu.ShouldNotBeNull();
        menu.Id.ShouldNotBe(Guid.Empty);
        menu.DisplayName.ShouldBe(name);
    }

    [Fact]
    public async Task UpdateAsync_ShouldWorkProperly_WithName()
    {
        var newName = "My New Name";
        var newUrl = "my-new-url";
        await WithUnitOfWorkAsync(async () =>
        {
            await MenuAdminAppService.UpdateAsync(TestData.MenuItem_1_Id, new MenuItemUpdateInput
            {
                DisplayName = newName,
                Url = newUrl
            });
        });

        var menu = await MenuRepository.FindAsync(TestData.MenuItem_1_Id);

        menu.ShouldNotBeNull();
        menu.DisplayName.ShouldBe(newName);
        menu.Url.ShouldBe(newUrl);
    }

    [Fact]
    public async Task UpdateAsync_ShouldRemoveRelation_WithoutPageId()
    {
        var newUrl = "/my-new-url";
        await WithUnitOfWorkAsync(async () =>
        {
            await MenuAdminAppService.UpdateAsync(
                TestData.MenuItem_4_With_Page_1_Id,
                new MenuItemUpdateInput
                {
                    DisplayName = TestData.MenuItem_4_With_Page_1_Name,
                    Url = newUrl,
                    PageId = null
                });
        });

        var menu = await MenuRepository.FindAsync(TestData.MenuItem_4_With_Page_1_Id);

        menu.ShouldNotBeNull();
        menu.Url.ShouldBe(newUrl);
        menu.PageId.ShouldBeNull();
    }

    [Fact]
    public async Task DeleteAsync_ShouldWorkProperly_WithExistingId()
    {
        await MenuAdminAppService.DeleteAsync(TestData.MenuItem_1_Id);

        var menu = await MenuRepository.FindAsync(TestData.MenuItem_1_Id);

        menu.ShouldBeNull();
    }

    [Fact]
    public async Task GetAvailableMenuOrderAsync_ShouldWorkProperly_WithParentId()
    {
        var order = await MenuAdminAppService.GetAvailableMenuOrderAsync(TestData.MenuItem_1_Id);

        order.ShouldBe(2); //has two items with order 0 and 1, so the next available order is 2
    }

    [Fact]
    public async Task GetAvailableMenuOrderAsync_ShouldWorkProperly_WithoutParentId()
    {
        var order = await MenuAdminAppService.GetAvailableMenuOrderAsync();

        order.ShouldBe(TestData.HighestMenuItemOrder + 1);
    }

    [Fact]
    public async Task CreateAsync_Should_Not_Exceed_The_Max_Depth()
    {
        Guid? parentId = null;
        for (var i = 0; i < MenuItemConsts.MaxDepth; i++)
        {
            parentId = (await MenuAdminAppService.CreateAsync(new MenuItemCreateInput { DisplayName = "Level " + i, ParentId = parentId })).Id;
        }

        var exception = await Should.ThrowAsync<BusinessException>(() =>
            MenuAdminAppService.CreateAsync(new MenuItemCreateInput { DisplayName = "Too deep", ParentId = parentId }));
        exception.Code.ShouldBe(CmsKitErrorCodes.Menus.MaxDepthExceeded);
    }

    [Fact]
    public async Task MoveMenuItemAsync_Should_Not_Move_A_Menu_Item_Under_Its_Child()
    {
        var parent = await MenuAdminAppService.CreateAsync(new MenuItemCreateInput { DisplayName = "Parent" });
        var child = await MenuAdminAppService.CreateAsync(new MenuItemCreateInput { DisplayName = "Child", ParentId = parent.Id });

        var exception = await Should.ThrowAsync<BusinessException>(() =>
            MenuAdminAppService.MoveMenuItemAsync(parent.Id, new MenuItemMoveInput { NewParentId = child.Id }));
        exception.Code.ShouldBe(CmsKitErrorCodes.Menus.CannotMoveUnderItself);
    }

    [Fact]
    public async Task MoveMenuItemAsync_Should_Not_Exceed_The_Max_Depth_With_The_Moved_Children()
    {
        Guid? parentId = null;
        for (var i = 0; i < MenuItemConsts.MaxDepth - 1; i++)
        {
            parentId = (await MenuAdminAppService.CreateAsync(new MenuItemCreateInput { DisplayName = "Level " + i, ParentId = parentId })).Id;
        }

        var root = await MenuAdminAppService.CreateAsync(new MenuItemCreateInput { DisplayName = "Root" });
        await MenuAdminAppService.CreateAsync(new MenuItemCreateInput { DisplayName = "Root child", ParentId = root.Id });

        var exception = await Should.ThrowAsync<BusinessException>(() =>
            MenuAdminAppService.MoveMenuItemAsync(root.Id, new MenuItemMoveInput { NewParentId = parentId }));
        exception.Code.ShouldBe(CmsKitErrorCodes.Menus.MaxDepthExceeded);
    }

    [Fact]
    public async Task CreateAsync_Should_Not_Add_A_Menu_Item_Under_A_Cycle()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await MenuRepository.InsertAsync(new MenuItem(first, "First", "/first", parentId: second));
        await MenuRepository.InsertAsync(new MenuItem(second, "Second", "/second", parentId: first));

        var exception = await Should.ThrowAsync<BusinessException>(() =>
            MenuAdminAppService.CreateAsync(new MenuItemCreateInput { DisplayName = "Child", ParentId = first }));
        exception.Code.ShouldBe(CmsKitErrorCodes.Menus.MaxDepthExceeded);
    }
}
