using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Caching;
using Volo.Abp.Features;
using Volo.Abp.GlobalFeatures;
using Volo.CmsKit.Features;
using Volo.CmsKit.GlobalFeatures;
using Volo.CmsKit.Menus;

namespace Volo.CmsKit.Public.Menus;

[RequiresFeature(CmsKitFeatures.MenuEnable)]
[RequiresGlobalFeature(typeof(MenuFeature))]
public class MenuItemPublicAppService : CmsKitPublicAppServiceBase, IMenuItemPublicAppService
{
    protected IMenuItemRepository MenuItemRepository { get; }
    protected IDistributedCache<List<MenuItemDto>> DistributedCache { get; }
    protected IPermissionChecker PermissionChecker { get; }

    protected static readonly string[] AllowedUrlSchemes = { "http", "https", "mailto", "tel", "sms" };

    public MenuItemPublicAppService(
        IMenuItemRepository menuRepository,
        IDistributedCache<List<MenuItemDto>> distributedCache,
        IPermissionChecker permissionChecker)
    {
        MenuItemRepository = menuRepository;
        DistributedCache = distributedCache;
        PermissionChecker = permissionChecker;
    }

    public virtual async Task<List<MenuItemDto>> GetListAsync()
    {
        var cachedMenu = await DistributedCache.GetOrAddAsync(
            MenuApplicationConsts.MainMenuCacheKey,
            async () =>
            {
                var menuItems = await MenuItemRepository.GetOrderedListAsync();

                if (menuItems == null)
                {
                    return new();
                }

                return ObjectMapper.Map<List<MenuItem>, List<MenuItemDto>>(menuItems);
            });

        return await FilterVisibleMenuItemsAsync(cachedMenu);
    }

    protected virtual async Task<List<MenuItemDto>> FilterVisibleMenuItemsAsync(List<MenuItemDto> menuItems)
    {
        if (menuItems.IsNullOrEmpty())
        {
            return new();
        }

        var permissionNames = menuItems.Where(x => !x.RequiredPermissionName.IsNullOrWhiteSpace())
            .Select(x => x.RequiredPermissionName).Distinct().ToArray();
        var grants = permissionNames.Length > 0
            ? await PermissionChecker.IsGrantedAsync(permissionNames)
            : new MultiplePermissionGrantResult();
        var children = menuItems.ToLookup(x => x.ParentId);
        var visibleIds = new HashSet<Guid>();
        var parents = new Queue<Guid?>();
        parents.Enqueue(null);
        while (parents.Count > 0)
        {
            foreach (var item in children[parents.Dequeue()])
            {
                if (!item.IsActive || (!item.RequiredPermissionName.IsNullOrWhiteSpace() &&
                    (!grants.Result.TryGetValue(item.RequiredPermissionName, out var grant) || grant != PermissionGrantResult.Granted)))
                {
                    continue;
                }

                if (visibleIds.Add(item.Id))
                {
                    parents.Enqueue(item.Id);
                }
            }
        }

        var visibleItems = menuItems.Where(x => visibleIds.Contains(x.Id)).ToList();
        foreach (var item in visibleItems.Where(x => !IsSafeUrl(x.Url)))
        {
            item.Url = "#";
        }

        return visibleItems;
    }

    // Browsers run scripts from schemes such as javascript:, so only relative URLs and a few navigation schemes
    // are rendered. The scheme is read as browsers do: leading and trailing spaces and control characters and any
    // tab or line break are ignored, and a scheme starts with a letter.
    private static readonly Regex UrlSchemeRegex = new(@"^([A-Za-z][A-Za-z0-9+.\-]*):");

    // Browsers treat both slashes and backslashes here as the start of another host, such as //example.com.
    private static readonly Regex ProtocolRelativeUrlRegex = new(@"^[/\\]{2}");

    private static readonly char[] SpaceAndControlCharacters = Enumerable.Range(0, 33).Select(x => (char)x).ToArray();

    protected virtual bool IsSafeUrl(string url)
    {
        if (url.IsNullOrWhiteSpace())
        {
            return true;
        }

        var normalizedUrl = new string(url.Trim(SpaceAndControlCharacters)
            .Where(c => c != '\t' && c != '\n' && c != '\r').ToArray());
        if (ProtocolRelativeUrlRegex.IsMatch(normalizedUrl))
        {
            return false;
        }

        var scheme = UrlSchemeRegex.Match(normalizedUrl);

        return !scheme.Success || AllowedUrlSchemes.Contains(scheme.Groups[1].Value, StringComparer.OrdinalIgnoreCase);
    }
}
