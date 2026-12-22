using System.Collections.Generic;

namespace Volo.Abp.Caching;

public static class UnitOfWorkCacheItemExtensions
{
    public static TValue? GetUnRemovedValueOrNull<TValue>(this UnitOfWorkCacheItem<TValue>? item)
        where TValue : class
    {
        return item != null && !item.IsRemoved ? item.Value : null;
    }

    internal static bool TryGetUowValue<TValue>(
        this Dictionary<string, UnitOfWorkCacheItem<TValue>> uowCache,
        string key,
        out TValue? value)
        where TValue : class
    {
        if (uowCache.TryGetValue(key, out var item))
        {
            if (item.IsRemoved)
            {
                value = null;
                return true;
            }

            if (item.Value != null)
            {
                value = item.Value;
                return true;
            }
        }

        value = null;
        return false;
    }

    internal static void SetUowValue<TValue>(
        this Dictionary<string, UnitOfWorkCacheItem<TValue>> uowCache,
        string key,
        TValue value)
        where TValue : class
    {
        if (uowCache.TryGetValue(key, out var item))
        {
            item.SetValue(value);
        }
        else
        {
            uowCache.Add(key, new UnitOfWorkCacheItem<TValue>(value));
        }
    }

    internal static void MarkUowValueRemoved<TValue>(
        this Dictionary<string, UnitOfWorkCacheItem<TValue>> uowCache,
        string key)
        where TValue : class
    {
        if (uowCache.TryGetValue(key, out var item))
        {
            item.RemoveValue();
        }
        else
        {
            uowCache.Add(key, new UnitOfWorkCacheItem<TValue>().RemoveValue());
        }
    }
}
