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

    /// <summary>
    /// Checks that the parent exists, that a menu item is not moved under itself or one of its children,
    /// and that the menu doesn't get deeper than <see cref="MenuItemConsts.MaxDepth"/>.
    /// </summary>
    public virtual void CheckParent(List<MenuItem> menuItems, Guid menuItemId, Guid? parentId)
    {
        if (!parentId.HasValue)
        {
            CheckDepth(GetSubtreeHeight(menuItems, menuItemId));
            return;
        }

        var menuItemsById = menuItems.ToDictionary(x => x.Id);
        if (!menuItemsById.ContainsKey(parentId.Value))
        {
            throw new EntityNotFoundException(typeof(MenuItem), parentId);
        }

        var level = 1;
        var visited = new HashSet<Guid>();
        for (Guid? current = parentId; current.HasValue && menuItemsById.TryGetValue(current.Value, out var ancestor); current = ancestor.ParentId)
        {
            if (ancestor.Id == menuItemId)
            {
                throw new BusinessException(CmsKitErrorCodes.Menus.CannotMoveUnderItself);
            }

            // A cycle saved by an earlier version makes the menu infinitely deep.
            if (!visited.Add(ancestor.Id))
            {
                CheckDepth(int.MaxValue);
            }

            level++;
        }

        CheckDepth(level + GetSubtreeHeight(menuItems, menuItemId) - 1);
    }

    protected virtual void CheckDepth(int depth)
    {
        if (depth > MenuItemConsts.MaxDepth)
        {
            throw new BusinessException(CmsKitErrorCodes.Menus.MaxDepthExceeded)
                .WithData("MaxDepth", MenuItemConsts.MaxDepth);
        }
    }

    protected virtual int GetSubtreeHeight(List<MenuItem> menuItems, Guid menuItemId)
    {
        var children = menuItems.Where(x => x.ParentId.HasValue).ToLookup(x => x.ParentId!.Value);
        var height = 1;
        var level = new List<Guid> { menuItemId };
        var visited = new HashSet<Guid> { menuItemId };
        while (true)
        {
            var next = level.SelectMany(id => children[id]).Select(x => x.Id).Where(visited.Add).ToList();
            if (next.Count == 0)
            {
                return height;
            }

            height++;
            level = next;
        }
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
