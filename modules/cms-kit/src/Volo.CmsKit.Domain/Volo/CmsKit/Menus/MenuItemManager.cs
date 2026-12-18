using JetBrains.Annotations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Uow;
using Volo.CmsKit.Pages;

namespace Volo.CmsKit.Menus;

public class MenuItemManager : CmsKitDomainServiceBase
{
    protected IMenuItemRepository MenuItemRepository { get; }

    public MenuItemManager(IMenuItemRepository menuRepository)
    {
        MenuItemRepository = menuRepository;
    }

    public virtual void SetPageUrl(MenuItem menuItem, Page page)
    {
        menuItem.SetPageId(page.Id);
        menuItem.SetUrl(page.Slug.EnsureStartsWith('/'));
    }

    public virtual void SetPageUrl(MenuItem menuItem, string url)
    {
        menuItem.SetPageId(null);
        menuItem.SetUrl(url);
    }

    [UnitOfWork]
    public virtual async Task MoveAsync(Guid menuItemId, Guid? newParentMenuItemId, int position = 0)
    {
        var menuItems = await MenuItemRepository.GetListAsync();

        var movedMenuItem = menuItems.FirstOrDefault(x => x.Id == menuItemId)
                       ?? throw new EntityNotFoundException(typeof(MenuItem), menuItemId);

        CheckParent(menuItems, movedMenuItem.Id, newParentMenuItemId);

        movedMenuItem.ParentId = newParentMenuItemId;
        movedMenuItem.Order = position;

        OrganizeTreeOrderForMenuItem(menuItems, movedMenuItem);

        await MenuItemRepository.UpdateManyAsync(menuItems);
    }

    public virtual void CheckParent(List<MenuItem> menuItems, Guid menuItemId, Guid? parentId)
    {
        var parentLevel = 0;
        if (parentId.HasValue)
        {
            var menuItemsById = menuItems.ToDictionary(x => x.Id);
            if (!menuItemsById.ContainsKey(parentId.Value))
            {
                throw new EntityNotFoundException(typeof(MenuItem), parentId);
            }

            // Bounded, so an existing cycle doesn't loop forever.
            for (var current = parentId; current.HasValue && parentLevel <= MenuItemConsts.MaxDepth; current = menuItemsById.GetOrDefault(current.Value)?.ParentId)
            {
                if (current == menuItemId)
                {
                    throw new BusinessException(CmsKitErrorCodes.Menus.CannotMoveUnderItself);
                }

                parentLevel++;
            }
        }

        if (parentLevel + GetSubtreeHeight(menuItems, menuItemId) > MenuItemConsts.MaxDepth)
        {
            throw new BusinessException(CmsKitErrorCodes.Menus.MaxDepthExceeded)
                .WithData("MaxDepth", MenuItemConsts.MaxDepth);
        }
    }

    protected virtual int GetSubtreeHeight(List<MenuItem> menuItems, Guid menuItemId)
    {
        var children = menuItems.Where(x => x.ParentId.HasValue).ToLookup(x => x.ParentId!.Value);
        var height = 1;
        var level = children[menuItemId].ToList();
        while (level.Count > 0 && height <= MenuItemConsts.MaxDepth)
        {
            height++;
            level = level.SelectMany(x => children[x.Id]).ToList();
        }

        return height;
    }

    public virtual void OrganizeTreeOrderForMenuItem(List<MenuItem> items, MenuItem menuItem)
    {
        var sameTree = items.Where(x => x.ParentId == menuItem.ParentId).OrderBy(x => x.Order).ToList();

        sameTree.Remove(menuItem); // Remove if exists to prevent misordering with same order number

        sameTree.Insert(menuItem.Order, menuItem);

        for (int i = 0; i < sameTree.Count; i++)
        {
            sameTree[i].Order = i;
        }
    }
}
