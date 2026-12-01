using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Caching;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities.Events;
using Volo.Abp.EventBus;

namespace Volo.CmsKit.Menus;

public class MenuChangedHandler :
  ILocalEventHandler<EntityUpdatedEventData<MenuItem>>,
  ILocalEventHandler<EntityDeletedEventData<MenuItem>>,
  ILocalEventHandler<EntityCreatedEventData<MenuItem>>,
  ITransientDependency
{
    protected IDistributedCache<List<MenuItemDto>> DistributedCache { get; }

    public MenuChangedHandler(IDistributedCache<List<MenuItemDto>> distributedCache)
    {
        DistributedCache = distributedCache;
    }

    // Remove after commit; removing before it lets a request cache the old menu until the cache expires.
    protected virtual Task RemoveMainMenuCacheAsync()
    {
        return DistributedCache.RemoveAsync(MenuApplicationConsts.MainMenuCacheKey, considerUow: true);
    }

    public Task HandleEventAsync(EntityUpdatedEventData<MenuItem> eventData)
    {
        return RemoveMainMenuCacheAsync();
    }

    public Task HandleEventAsync(EntityDeletedEventData<MenuItem> eventData)
    {
        return RemoveMainMenuCacheAsync();
    }

    public Task HandleEventAsync(EntityCreatedEventData<MenuItem> eventData)
    {
        return RemoveMainMenuCacheAsync();
    }
}
