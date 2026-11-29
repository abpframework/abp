using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp.Caching.Hybrid;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Testing;
using Volo.Abp.Uow;
using Xunit;

namespace Volo.Abp.Caching;

public class DistributedCache_Uow_Remove_Tests : AbpIntegratedTest<AbpCachingTestModule>
{
    private readonly IDistributedCache<PersonCacheItem> _personCache;
    private readonly IHybridCache<PersonCacheItem> _hybridCache;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly ICurrentTenant _currentTenant;

    public DistributedCache_Uow_Remove_Tests()
    {
        _personCache = GetRequiredService<IDistributedCache<PersonCacheItem>>();
        _hybridCache = GetRequiredService<IHybridCache<PersonCacheItem>>();
        _unitOfWorkManager = GetRequiredService<IUnitOfWorkManager>();
        _currentTenant = GetRequiredService<ICurrentTenant>();
    }

    [Fact]
    public async Task RemoveAsync_Should_Hide_Shared_Value_Within_Uow()
    {
        var key = Guid.NewGuid().ToString();
        await _personCache.SetAsync(key, new PersonCacheItem("old"));

        using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
        {
            await _personCache.RemoveAsync(key, considerUow: true);

            (await _personCache.GetAsync(key, considerUow: true)).ShouldBeNull();
            (await _personCache.GetAsync(key, considerUow: false))!.Name.ShouldBe("old");

            await uow.RollbackAsync();
        }

        (await _personCache.GetAsync(key))!.Name.ShouldBe("old");
    }

    [Fact]
    public void Remove_Should_Hide_Shared_Value_Within_Uow()
    {
        var key = Guid.NewGuid().ToString();
        _personCache.Set(key, new PersonCacheItem("old"));

        using (_unitOfWorkManager.Begin(requiresNew: true))
        {
            _personCache.Remove(key, considerUow: true);

            _personCache.Get(key, considerUow: true).ShouldBeNull();
        }

        _personCache.Get(key)!.Name.ShouldBe("old");
    }

    [Fact]
    public async Task SetAsync_Then_RemoveAsync_Should_Hide_Shared_Value_Within_Uow()
    {
        var key = Guid.NewGuid().ToString();
        await _personCache.SetAsync(key, new PersonCacheItem("old"));

        using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
        {
            await _personCache.SetAsync(key, new PersonCacheItem("new"), considerUow: true);
            await _personCache.RemoveAsync(key, considerUow: true);

            (await _personCache.GetAsync(key, considerUow: true)).ShouldBeNull();

            await uow.RollbackAsync();
        }

        (await _personCache.GetAsync(key))!.Name.ShouldBe("old");
    }

    [Fact]
    public async Task RemoveAsync_Then_SetAsync_Should_Return_New_Value_Within_Uow()
    {
        var key = Guid.NewGuid().ToString();
        await _personCache.SetAsync(key, new PersonCacheItem("old"));

        using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
        {
            await _personCache.RemoveAsync(key, considerUow: true);
            await _personCache.SetAsync(key, new PersonCacheItem("new"), considerUow: true);

            (await _personCache.GetAsync(key, considerUow: true))!.Name.ShouldBe("new");

            await uow.CompleteAsync();
        }

        (await _personCache.GetAsync(key))!.Name.ShouldBe("new");
    }

    [Fact]
    public async Task RemoveAsync_Should_Remove_Shared_Value_On_Complete()
    {
        var key = Guid.NewGuid().ToString();
        await _personCache.SetAsync(key, new PersonCacheItem("old"));

        using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
        {
            await _personCache.RemoveAsync(key, considerUow: true);
            await uow.CompleteAsync();
        }

        (await _personCache.GetAsync(key)).ShouldBeNull();
    }

    [Fact]
    public async Task RemoveManyAsync_Should_Hide_Shared_Values_Within_Uow_For_GetManyAsync()
    {
        var keepKey = Guid.NewGuid().ToString();
        var dropKey = Guid.NewGuid().ToString();
        await _personCache.SetAsync(keepKey, new PersonCacheItem("keep"));
        await _personCache.SetAsync(dropKey, new PersonCacheItem("drop"));

        using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
        {
            await _personCache.RemoveManyAsync(new[] { dropKey }, considerUow: true);

            var values = await _personCache.GetManyAsync(new[] { keepKey, dropKey }, considerUow: true);
            values.Select(x => x.Key).ShouldBe(new[] { keepKey, dropKey });
            values[0].Value!.Name.ShouldBe("keep");
            values[1].Value.ShouldBeNull();

            (await _personCache.GetAsync(dropKey, considerUow: true)).ShouldBeNull();

            await uow.RollbackAsync();
        }

        (await _personCache.GetAsync(dropKey))!.Name.ShouldBe("drop");
    }

    [Fact]
    public void RemoveMany_Should_Hide_Shared_Values_Within_Uow_For_GetMany()
    {
        var keepKey = Guid.NewGuid().ToString();
        var dropKey = Guid.NewGuid().ToString();
        _personCache.Set(keepKey, new PersonCacheItem("keep"));
        _personCache.Set(dropKey, new PersonCacheItem("drop"));

        using (_unitOfWorkManager.Begin(requiresNew: true))
        {
            _personCache.RemoveMany(new[] { dropKey }, considerUow: true);

            var values = _personCache.GetMany(new[] { keepKey, dropKey }, considerUow: true);
            values.Select(x => x.Key).ShouldBe(new[] { keepKey, dropKey });
            values[0].Value!.Name.ShouldBe("keep");
            values[1].Value.ShouldBeNull();

            _personCache.GetOrAddMany(
                new[] { keepKey, dropKey },
                missingKeys => missingKeys.Select(k => new KeyValuePair<string, PersonCacheItem>(k, new PersonCacheItem("factory"))).ToList(),
                considerUow: true
            ).Select(x => x.Value!.Name).ShouldBe(new[] { "keep", "factory" });
        }

        _personCache.Get(dropKey)!.Name.ShouldBe("drop");
    }

    [Fact]
    public async Task GetOrAddAsync_After_RemoveAsync_Should_Use_Factory_Within_Uow()
    {
        var key = Guid.NewGuid().ToString();
        await _personCache.SetAsync(key, new PersonCacheItem("old"));

        using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
        {
            await _personCache.RemoveAsync(key, considerUow: true);

            var value = await _personCache.GetOrAddAsync(key, () => Task.FromResult(new PersonCacheItem("factory")), considerUow: true);
            value!.Name.ShouldBe("factory");

            (await _personCache.GetAsync(key, considerUow: true))!.Name.ShouldBe("factory");

            await uow.RollbackAsync();
        }

        (await _personCache.GetAsync(key))!.Name.ShouldBe("old");
    }

    [Fact]
    public void GetOrAdd_After_Remove_Should_Use_Factory_Within_Uow()
    {
        var key = Guid.NewGuid().ToString();
        _personCache.Set(key, new PersonCacheItem("old"));

        using (_unitOfWorkManager.Begin(requiresNew: true))
        {
            _personCache.Remove(key, considerUow: true);

            _personCache.GetOrAdd(key, () => new PersonCacheItem("factory"), considerUow: true)!.Name.ShouldBe("factory");
        }

        _personCache.Get(key)!.Name.ShouldBe("old");
    }

    [Fact]
    public async Task GetOrAddManyAsync_After_RemoveManyAsync_Should_Use_Factory_Only_For_Removed_Keys()
    {
        var sharedKey = Guid.NewGuid().ToString();
        var removedKey = Guid.NewGuid().ToString();
        var uowKey = Guid.NewGuid().ToString();
        await _personCache.SetAsync(sharedKey, new PersonCacheItem("shared"));
        await _personCache.SetAsync(removedKey, new PersonCacheItem("old"));
        await _personCache.SetAsync(uowKey, new PersonCacheItem("old"));

        using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
        {
            await _personCache.SetAsync(uowKey, new PersonCacheItem("uow"), considerUow: true);
            await _personCache.RemoveManyAsync(new[] { removedKey }, considerUow: true);

            var factoryKeys = new List<string>();
            var values = await _personCache.GetOrAddManyAsync(
                new[] { sharedKey, removedKey, uowKey },
                missingKeys =>
                {
                    factoryKeys.AddRange(missingKeys);
                    return Task.FromResult(missingKeys.Select(k => new KeyValuePair<string, PersonCacheItem>(k, new PersonCacheItem("factory"))).ToList());
                },
                considerUow: true);

            factoryKeys.ShouldBe(new[] { removedKey });
            values.Select(x => x.Key).ShouldBe(new[] { sharedKey, removedKey, uowKey });
            values.Select(x => x.Value!.Name).ShouldBe(new[] { "shared", "factory", "uow" });

            await uow.RollbackAsync();
        }

        (await _personCache.GetAsync(removedKey))!.Name.ShouldBe("old");
        (await _personCache.GetAsync(uowKey))!.Name.ShouldBe("old");
    }

    [Fact]
    public async Task Null_Value_In_Uow_Should_Not_Hide_Shared_Value()
    {
        var key = Guid.NewGuid().ToString();

        using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
        {
            (await _personCache.GetOrAddAsync(key, () => Task.FromResult<PersonCacheItem>(null!), considerUow: true)).ShouldBeNull();

            using (var innerUow = _unitOfWorkManager.Begin(requiresNew: true))
            {
                await _personCache.SetAsync(key, new PersonCacheItem("new"));
                await innerUow.CompleteAsync();
            }

            _personCache.Get(key, considerUow: true)!.Name.ShouldBe("new");
            (await _personCache.GetAsync(key, considerUow: true))!.Name.ShouldBe("new");
            (await _personCache.GetManyAsync(new[] { key }, considerUow: true)).Single().Value!.Name.ShouldBe("new");

            await uow.RollbackAsync();
        }
    }

    [Fact]
    public async Task Null_Factory_Value_After_Remove_Should_Keep_Removed_Marker()
    {
        var key = Guid.NewGuid().ToString();
        var hybridKey = Guid.NewGuid().ToString();
        await _personCache.SetAsync(key, new PersonCacheItem("old"));
        await _hybridCache.SetAsync(hybridKey, new PersonCacheItem("old"));

        using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
        {
            await _personCache.RemoveAsync(key, considerUow: true);
            (await _personCache.GetOrAddAsync(key, () => Task.FromResult<PersonCacheItem>(null!), considerUow: true)).ShouldBeNull();
            (await _personCache.GetAsync(key, considerUow: true)).ShouldBeNull();
            _personCache.Get(key, considerUow: true).ShouldBeNull();

            await _hybridCache.RemoveAsync(hybridKey, considerUow: true);
            (await _hybridCache.GetOrCreateAsync(hybridKey, () => Task.FromResult<PersonCacheItem>(null!), considerUow: true)).ShouldBeNull();
            (await _hybridCache.GetOrCreateAsync(hybridKey, () => Task.FromResult(new PersonCacheItem("retry")), considerUow: true))!
                .Name.ShouldBe("retry");

            await uow.RollbackAsync();
        }

        (await _personCache.GetAsync(key))!.Name.ShouldBe("old");
    }

    [Fact]
    public async Task GetMany_Should_Keep_Duplicate_Keys_Within_Uow()
    {
        var sharedKey = Guid.NewGuid().ToString();
        var missingKey = Guid.NewGuid().ToString();
        await _personCache.SetAsync(sharedKey, new PersonCacheItem("shared"));
        var keys = new[] { sharedKey, missingKey, sharedKey };

        using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
        {
            _personCache.GetMany(keys, considerUow: true)
                .Select(x => x.Value?.Name).ShouldBe(new[] { "shared", null, "shared" });
            (await _personCache.GetManyAsync(keys, considerUow: true))
                .Select(x => x.Value?.Name).ShouldBe(new[] { "shared", null, "shared" });

            await _personCache.RemoveAsync(missingKey, considerUow: true);

            _personCache.GetMany(keys, considerUow: true)
                .Select(x => x.Value?.Name).ShouldBe(new[] { "shared", null, "shared" });
            (await _personCache.GetManyAsync(keys, considerUow: true))
                .Select(x => x.Value?.Name).ShouldBe(new[] { "shared", null, "shared" });

            await uow.RollbackAsync();
        }
    }

    [Fact]
    public async Task Failed_OptionsFactory_Should_Keep_Removed_Marker()
    {
        var key = Guid.NewGuid().ToString();
        await _personCache.SetAsync(key, new PersonCacheItem("old"));
        await _hybridCache.SetAsync(key + "-hybrid", new PersonCacheItem("old"));

        using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
        {
            await _personCache.RemoveAsync(key, considerUow: true);
            await Should.ThrowAsync<Exception>(() => _personCache.GetOrAddAsync(
                key,
                () => Task.FromResult(new PersonCacheItem("factory")),
                () => throw new Exception("Options factory failed."),
                hideErrors: false,
                considerUow: true));
            (await _personCache.GetAsync(key, considerUow: true)).ShouldBeNull();

            Should.Throw<Exception>(() => _personCache.GetOrAdd(
                key,
                () => new PersonCacheItem("factory"),
                () => throw new Exception("Options factory failed."),
                hideErrors: false,
                considerUow: true));
            _personCache.Get(key, considerUow: true).ShouldBeNull();

            await _hybridCache.RemoveAsync(key + "-hybrid", considerUow: true);
            await Should.ThrowAsync<Exception>(() => _hybridCache.GetOrCreateAsync(
                key + "-hybrid",
                () => Task.FromResult(new PersonCacheItem("factory")),
                () => throw new Exception("Options factory failed."),
                hideErrors: false,
                considerUow: true));
            (await _hybridCache.GetOrCreateAsync(key + "-hybrid", () => Task.FromResult(new PersonCacheItem("retry")), considerUow: true))!
                .Name.ShouldBe("retry");

            await uow.RollbackAsync();
        }
    }

    [Fact]
    public async Task Uow_Cache_Of_Tenant_Should_Not_Collide_With_Similar_Cache_Name_Of_Host()
    {
        var key = Guid.NewGuid().ToString();
        var cache = GetRequiredService<IDistributedCache<SimilarNameCacheItem>>();
        var tenantSuffixedCache = GetRequiredService<IDistributedCache<TenantSuffixedNameCacheItem>>();
        await tenantSuffixedCache.SetAsync(key, new TenantSuffixedNameCacheItem { Value = "host" });

        using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
        {
            using (_currentTenant.Change(SimilarNameCacheItem.TenantId))
            {
                await cache.RemoveAsync(key, considerUow: true);
            }

            (await tenantSuffixedCache.GetAsync(key, considerUow: true))!.Value.ShouldBe("host");

            await uow.RollbackAsync();
        }
    }

    [Fact]
    public async Task GetOrAddMany_Should_Return_Duplicate_Keys_Found_In_Uow()
    {
        var key = Guid.NewGuid().ToString();

        using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
        {
            await _personCache.SetAsync(key, new PersonCacheItem("uow"), considerUow: true);

            _personCache.GetOrAddMany(
                new[] { key, key },
                missingKeys => throw new Exception("Factory should not be called."),
                considerUow: true
            ).Select(x => x.Value!.Name).ShouldBe(new[] { "uow", "uow" });

            (await _personCache.GetOrAddManyAsync(
                new[] { key, key },
                missingKeys => throw new Exception("Factory should not be called."),
                considerUow: true
            )).Select(x => x.Value!.Name).ShouldBe(new[] { "uow", "uow" });

            await uow.RollbackAsync();
        }
    }

    [Fact]
    public async Task RemoveAsync_Should_Not_Hide_Same_Key_Of_Another_Tenant_Within_Uow()
    {
        var key = Guid.NewGuid().ToString();
        var hybridKey = Guid.NewGuid().ToString();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        using (_currentTenant.Change(tenantA))
        {
            await _personCache.SetAsync(key, new PersonCacheItem("A"));
            await _hybridCache.SetAsync(hybridKey, new PersonCacheItem("A"));
        }

        using (_currentTenant.Change(tenantB))
        {
            await _personCache.SetAsync(key, new PersonCacheItem("B"));
            await _hybridCache.SetAsync(hybridKey, new PersonCacheItem("B"));
        }

        using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
        {
            using (_currentTenant.Change(tenantA))
            {
                await _personCache.RemoveAsync(key, considerUow: true);
                await _hybridCache.RemoveAsync(hybridKey, considerUow: true);
                (await _personCache.GetAsync(key, considerUow: true)).ShouldBeNull();
            }

            using (_currentTenant.Change(tenantB))
            {
                (await _personCache.GetAsync(key, considerUow: true))!.Name.ShouldBe("B");

                (await _personCache.GetManyAsync(new[] { key }, considerUow: true)).Single().Value!.Name.ShouldBe("B");

                var hybridValue = await _hybridCache.GetOrCreateAsync(hybridKey, () => Task.FromResult(new PersonCacheItem("factory")), considerUow: true);
                hybridValue!.Name.ShouldBe("B");

                await _personCache.SetAsync(key, new PersonCacheItem("B2"), considerUow: true);
            }

            using (_currentTenant.Change(tenantA))
            {
                (await _personCache.GetAsync(key, considerUow: true)).ShouldBeNull();
            }

            using (_currentTenant.Change(tenantB))
            {
                (await _personCache.GetAsync(key, considerUow: true))!.Name.ShouldBe("B2");
            }

            await uow.RollbackAsync();
        }

        using (_currentTenant.Change(tenantA))
        {
            (await _personCache.GetAsync(key))!.Name.ShouldBe("A");
        }

        using (_currentTenant.Change(tenantB))
        {
            (await _personCache.GetAsync(key))!.Name.ShouldBe("B");
        }
    }

    [Fact]
    public async Task HybridCache_RemoveAsync_Should_Hide_Shared_Value_Within_Uow()
    {
        var key = Guid.NewGuid().ToString();
        await _hybridCache.SetAsync(key, new PersonCacheItem("old"));

        using (var uow = _unitOfWorkManager.Begin(requiresNew: true))
        {
            await _hybridCache.RemoveAsync(key, considerUow: true);

            var value = await _hybridCache.GetOrCreateAsync(key, () => Task.FromResult(new PersonCacheItem("factory")), considerUow: true);
            value!.Name.ShouldBe("factory");

            await uow.RollbackAsync();
        }

        var sharedValue = await _hybridCache.GetOrCreateAsync(key, () => Task.FromResult(new PersonCacheItem("unexpected")));
        sharedValue!.Name.ShouldBe("old");
    }
}

public class DistributedCache_Uow_Custom_Key_Normalizer_Tests : AbpIntegratedTest<AbpCachingTestModule>
{
    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Transient<IDistributedCacheKeyNormalizer, NonEmptyKeyNormalizer>());
    }

    [Fact]
    public async Task Should_Not_Pass_Empty_Key_To_Key_Normalizer_Within_Uow()
    {
        var personCache = GetRequiredService<IDistributedCache<PersonCacheItem>>();
        var hybridCache = GetRequiredService<IHybridCache<PersonCacheItem>>();
        var key = Guid.NewGuid().ToString();
        await personCache.SetAsync(key, new PersonCacheItem("old"));

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true))
        {
            await personCache.RemoveAsync(key, hideErrors: false, considerUow: true);
            (await personCache.GetAsync(key, hideErrors: false, considerUow: true)).ShouldBeNull();

            var hybridValue = await hybridCache.GetOrCreateAsync(key, () => Task.FromResult(new PersonCacheItem("factory")), hideErrors: false, considerUow: true);
            hybridValue!.Name.ShouldBe("factory");

            await uow.RollbackAsync();
        }
    }

    private class NonEmptyKeyNormalizer : DistributedCacheKeyNormalizer
    {
        public NonEmptyKeyNormalizer(ICurrentTenant currentTenant, IOptions<AbpDistributedCacheOptions> distributedCacheOptions)
            : base(currentTenant, distributedCacheOptions)
        {
        }

        public override string NormalizeKey(DistributedCacheKeyNormalizeArgs args)
        {
            ArgumentException.ThrowIfNullOrEmpty(args.Key);
            return base.NormalizeKey(args);
        }
    }
}

public class DistributedCache_Uow_Remove_Fallback_Provider_Tests : AbpIntegratedTest<AbpCachingTestModule>
{
    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Singleton<IDistributedCache, MemoryDistributedCache>());
    }

    [Fact]
    public async Task Should_Hide_Removed_Keys_Within_Uow()
    {
        GetRequiredService<IDistributedCache>().ShouldNotBeAssignableTo<ICacheSupportsMultipleItems>();

        var personCache = GetRequiredService<IDistributedCache<PersonCacheItem>>();
        var keepKey = Guid.NewGuid().ToString();
        var dropKey = Guid.NewGuid().ToString();
        await personCache.SetAsync(keepKey, new PersonCacheItem("keep"));
        await personCache.SetAsync(dropKey, new PersonCacheItem("drop"));

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true))
        {
            personCache.RemoveMany(new[] { dropKey }, considerUow: true);

            personCache.GetMany(new[] { keepKey, dropKey }, considerUow: true)
                .Select(x => x.Value?.Name).ShouldBe(new[] { "keep", null });

            (await personCache.GetManyAsync(new[] { keepKey, dropKey }, considerUow: true))
                .Select(x => x.Value?.Name).ShouldBe(new[] { "keep", null });

            var factoryKeys = new List<string>();
            (await personCache.GetOrAddManyAsync(
                new[] { keepKey, dropKey },
                missingKeys =>
                {
                    factoryKeys.AddRange(missingKeys);
                    return Task.FromResult(missingKeys.Select(k => new KeyValuePair<string, PersonCacheItem>(k, new PersonCacheItem("factory"))).ToList());
                },
                considerUow: true
            )).Select(x => x.Value!.Name).ShouldBe(new[] { "keep", "factory" });
            factoryKeys.ShouldBe(new[] { dropKey });

            await uow.RollbackAsync();
        }

        (await personCache.GetAsync(dropKey))!.Name.ShouldBe("drop");
    }
}

[CacheName("SimilarNameCache")]
public class SimilarNameCacheItem
{
    public const string TenantIdString = "3a1f0000-0000-0000-0000-000000000001";

    public static readonly Guid TenantId = Guid.Parse(TenantIdString);

    public string Value { get; set; } = default!;
}

[CacheName("SimilarNameCache,t:" + SimilarNameCacheItem.TenantIdString)]
public class TenantSuffixedNameCacheItem
{
    public string Value { get; set; } = default!;
}

public class DistributedCache_Uow_Key_Identity_Tests : AbpIntegratedTest<AbpCachingTestModule>
{
    [Fact]
    public async Task Equivalent_Complex_Keys_Should_Share_Uow_State()
    {
        var personCache = GetRequiredService<IDistributedCache<PersonCacheItem, ComplexObjectAsCacheKey>>();
        var name = Guid.NewGuid().ToString();
        var key1 = new ComplexObjectAsCacheKey { Name = name, Age = 42 };
        var key2 = new ComplexObjectAsCacheKey { Name = name, Age = 42 };
        await personCache.SetAsync(key1, new PersonCacheItem("old"));

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true))
        {
            await personCache.RemoveAsync(key1, considerUow: true);

            (await personCache.GetAsync(key2, considerUow: true)).ShouldBeNull();
            personCache.Get(key2, considerUow: true).ShouldBeNull();
            (await personCache.GetManyAsync(new[] { key2 }, considerUow: true)).Single().Value.ShouldBeNull();

            await personCache.SetAsync(key2, new PersonCacheItem("new"), considerUow: true);
            (await personCache.GetAsync(key1, considerUow: true))!.Name.ShouldBe("new");

            await uow.RollbackAsync();
        }

        (await personCache.GetAsync(key2))!.Name.ShouldBe("old");
    }

    [Fact]
    public async Task Keys_With_Different_Normalized_Values_Should_Not_Share_Uow_State()
    {
        var personCache = GetRequiredService<IDistributedCache<PersonCacheItem, decimal>>();
        var key1 = 1.0m;
        var key2 = 1.00m;
        await personCache.SetAsync(key1, new PersonCacheItem("first"));
        await personCache.SetAsync(key2, new PersonCacheItem("second"));

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true))
        {
            await personCache.RemoveAsync(key1, considerUow: true);

            (await personCache.GetAsync(key1, considerUow: true)).ShouldBeNull();
            (await personCache.GetAsync(key2, considerUow: true))!.Name.ShouldBe("second");

            await uow.RollbackAsync();
        }
    }

    [Fact]
    public async Task Deferred_Operations_Should_Use_The_Tenant_At_Call_Time()
    {
        var personCache = GetRequiredService<IDistributedCache<PersonCacheItem>>();
        var hybridCache = GetRequiredService<IHybridCache<PersonCacheItem>>();
        var currentTenant = GetRequiredService<ICurrentTenant>();
        var key = Guid.NewGuid().ToString();
        var hybridKey = Guid.NewGuid().ToString();
        var setKey = Guid.NewGuid().ToString();
        var tenantId = Guid.NewGuid();

        await personCache.SetAsync(key, new PersonCacheItem("host"));
        await hybridCache.SetAsync(hybridKey, new PersonCacheItem("host"));
        using (currentTenant.Change(tenantId))
        {
            await personCache.SetAsync(key, new PersonCacheItem("tenant"));
            await hybridCache.SetAsync(hybridKey, new PersonCacheItem("tenant"));
        }

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true))
        {
            using (currentTenant.Change(tenantId))
            {
                await personCache.RemoveAsync(key, considerUow: true);
                await hybridCache.RemoveAsync(hybridKey, considerUow: true);
                await personCache.SetManyAsync(new[] { new KeyValuePair<string, PersonCacheItem>(setKey, new PersonCacheItem("tenant")) }, considerUow: true);
            }

            await uow.CompleteAsync();
        }

        (await personCache.GetAsync(key))!.Name.ShouldBe("host");
        (await personCache.GetAsync(setKey)).ShouldBeNull();
        (await hybridCache.GetOrCreateAsync(hybridKey, () => Task.FromResult(new PersonCacheItem("factory"))))!.Name.ShouldBe("host");

        using (currentTenant.Change(tenantId))
        {
            (await personCache.GetAsync(key)).ShouldBeNull();
            (await personCache.GetAsync(setKey))!.Name.ShouldBe("tenant");
            (await hybridCache.GetOrCreateAsync(hybridKey, () => Task.FromResult(new PersonCacheItem("factory"))))!.Name.ShouldBe("factory");
        }
    }

    [Fact]
    public async Task HybridCache_Null_Factory_Value_After_Remove_Should_Not_Be_Cached_On_Complete()
    {
        var hybridCache = GetRequiredService<IHybridCache<PersonCacheItem>>();
        var key = Guid.NewGuid().ToString();
        await hybridCache.SetAsync(key, new PersonCacheItem("old"));

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true))
        {
            await hybridCache.RemoveAsync(key, considerUow: true);
            (await hybridCache.GetOrCreateAsync(key, () => Task.FromResult<PersonCacheItem>(null!), considerUow: true)).ShouldBeNull();

            await uow.CompleteAsync();
        }

        (await hybridCache.GetOrCreateAsync(key, () => Task.FromResult(new PersonCacheItem("retry"))))!.Name.ShouldBe("retry");
    }
}

public class DistributedCache_Uow_Tenant_Shared_Key_Normalizer_Tests : AbpIntegratedTest<AbpCachingTestModule>
{
    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Transient<IDistributedCacheKeyNormalizer, TenantSharedKeyNormalizer>());
    }

    [Fact]
    public async Task Should_Share_Uow_State_When_Normalizer_Shares_Key_Across_Tenants()
    {
        var personCache = GetRequiredService<IDistributedCache<PersonCacheItem>>();
        var hybridCache = GetRequiredService<IHybridCache<PersonCacheItem>>();
        var currentTenant = GetRequiredService<ICurrentTenant>();
        var key = Guid.NewGuid().ToString();
        var hybridKey = Guid.NewGuid().ToString();
        await personCache.SetAsync(key, new PersonCacheItem("old"));
        await hybridCache.SetAsync(hybridKey, new PersonCacheItem("old"));

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true))
        {
            using (currentTenant.Change(Guid.NewGuid()))
            {
                await personCache.SetAsync(key, new PersonCacheItem("uow"), considerUow: true);
                await hybridCache.SetAsync(hybridKey, new PersonCacheItem("uow"), considerUow: true);
            }

            using (currentTenant.Change(Guid.NewGuid()))
            {
                (await personCache.GetAsync(key, considerUow: true))!.Name.ShouldBe("uow");
                (await hybridCache.GetOrCreateAsync(hybridKey, () => Task.FromResult(new PersonCacheItem("factory")), considerUow: true))!
                    .Name.ShouldBe("uow");

                await personCache.RemoveAsync(key, considerUow: true);
            }

            (await personCache.GetAsync(key, considerUow: true)).ShouldBeNull();

            await uow.RollbackAsync();
        }
    }

    private class TenantSharedKeyNormalizer : DistributedCacheKeyNormalizer
    {
        public TenantSharedKeyNormalizer(ICurrentTenant currentTenant, IOptions<AbpDistributedCacheOptions> distributedCacheOptions)
            : base(currentTenant, distributedCacheOptions)
        {
        }

        public override string NormalizeKey(DistributedCacheKeyNormalizeArgs args)
        {
            return $"c:{args.CacheName},k:{args.Key}";
        }
    }
}

public class DistributedCache_Uow_Extension_Point_Tests : AbpIntegratedTest<AbpCachingTestModule>
{
    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Singleton(typeof(IDistributedCache<,>), typeof(ReversingDistributedCache<,>)));
    }

    [Fact]
    public async Task Batch_Operations_Within_Uow_Should_Use_Overridden_Conversions_And_Merge_By_Key()
    {
        var personCache = GetRequiredService<IDistributedCache<PersonCacheItem, string>>();
        var cache = personCache.ShouldBeOfType<ReversingDistributedCache<PersonCacheItem, string>>();
        var key1 = Guid.NewGuid().ToString();
        var key2 = Guid.NewGuid().ToString();
        var key3 = Guid.NewGuid().ToString();
        await personCache.SetAsync(key1, new PersonCacheItem("one"));
        await personCache.SetAsync(key2, new PersonCacheItem("two"));

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true))
        {
            personCache.GetMany(new[] { key1, key2, key3 }, considerUow: true)
                .Select(x => x.Value?.Name).ShouldBe(new[] { "one", "two", null });
            (await personCache.GetManyAsync(new[] { key1, key2, key3 }, considerUow: true))
                .Select(x => x.Value?.Name).ShouldBe(new[] { "one", "two", null });

            (await personCache.GetOrAddManyAsync(
                new[] { key1, key2, key3 },
                missingKeys => Task.FromResult(missingKeys.Select(k => new KeyValuePair<string, PersonCacheItem>(k, new PersonCacheItem("factory"))).ToList()),
                considerUow: true
            )).Select(x => x.Value!.Name).ShouldBe(new[] { "one", "two", "factory" });

            cache.ToCacheItemsCount.ShouldBe(3);
            cache.ToRawCacheItemsCount.ShouldBe(0);

            await uow.CompleteAsync();
        }

        cache.ToRawCacheItemsCount.ShouldBe(1);
        (await personCache.GetAsync(key3))!.Name.ShouldBe("factory");
    }

    [Fact]
    public async Task Batch_Read_Within_Uow_Should_Read_Duplicate_Shared_Keys_Once()
    {
        var personCache = GetRequiredService<IDistributedCache<PersonCacheItem, string>>();
        var cache = personCache.ShouldBeOfType<ReversingDistributedCache<PersonCacheItem, string>>();
        var key = Guid.NewGuid().ToString();
        await personCache.SetAsync(key, new PersonCacheItem("shared"));

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true))
        {
            (await personCache.GetManyAsync(new[] { key, key, key }, considerUow: true))
                .Select(x => x.Value!.Name).ShouldBe(new[] { "shared", "shared", "shared" });

            cache.ConvertedKeyCounts.ShouldBe(new[] { 1 });

            await uow.RollbackAsync();
        }
    }

    [Fact]
    public void GetOrAddMany_Without_Uow_Should_Pass_Duplicate_Missing_Keys_To_Factory()
    {
        var personCache = GetRequiredService<IDistributedCache<PersonCacheItem, string>>();
        var key = Guid.NewGuid().ToString();
        var factoryKeys = new List<string>();

        personCache.GetOrAddMany(
            new[] { key, key },
            missingKeys =>
            {
                factoryKeys.AddRange(missingKeys);
                return missingKeys.Distinct().Select(k => new KeyValuePair<string, PersonCacheItem>(k, new PersonCacheItem("factory"))).ToList();
            }
        ).Select(x => x.Value!.Name).ShouldBe(new[] { "factory", "factory" });

        factoryKeys.ShouldBe(new[] { key, key });
    }

    public class ReversingDistributedCache<TCacheItem, TCacheKey> : DistributedCache<TCacheItem, TCacheKey>
        where TCacheItem : class
        where TCacheKey : notnull
    {
        public int ToCacheItemsCount { get; private set; }

        public int ToRawCacheItemsCount { get; private set; }

        public ReversingDistributedCache(
            IOptions<AbpDistributedCacheOptions> distributedCacheOption,
            IDistributedCache cache,
            Volo.Abp.Threading.ICancellationTokenProvider cancellationTokenProvider,
            IDistributedCacheSerializer serializer,
            IDistributedCacheKeyNormalizer keyNormalizer,
            IServiceScopeFactory serviceScopeFactory,
            IUnitOfWorkManager unitOfWorkManager)
            : base(distributedCacheOption, cache, cancellationTokenProvider, serializer, keyNormalizer, serviceScopeFactory, unitOfWorkManager)
        {
        }

        public List<int> ConvertedKeyCounts { get; } = new();

        protected override KeyValuePair<TCacheKey, TCacheItem>[] ToCacheItems(byte[][] itemBytes, TCacheKey[] itemKeys)
        {
            ToCacheItemsCount++;
            ConvertedKeyCounts.Add(itemKeys.Length);
            return base.ToCacheItems(itemBytes, itemKeys).Reverse().ToArray();
        }

        protected override KeyValuePair<string, byte[]>[] ToRawCacheItems(KeyValuePair<TCacheKey, TCacheItem>[] items)
        {
            ToRawCacheItemsCount++;
            return base.ToRawCacheItems(items);
        }
    }
}

public class DistributedCache_Uow_Throwing_Key_Normalizer_Tests : AbpIntegratedTest<AbpCachingTestModule>
{
    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Transient<IDistributedCacheKeyNormalizer, ThrowingKeyNormalizer>());
    }

    [Fact]
    public async Task Should_Hide_Key_Normalizer_Errors_When_HideErrors_Is_True()
    {
        var personCache = GetRequiredService<IDistributedCache<PersonCacheItem>>();
        var hybridCache = GetRequiredService<IHybridCache<PersonCacheItem>>();
        var keys = new[] { ThrowingKeyNormalizer.InvalidKey };

        foreach (var considerUow in new[] { false, true })
        {
            using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true))
            {
                personCache.Get(ThrowingKeyNormalizer.InvalidKey, hideErrors: true, considerUow: considerUow).ShouldBeNull();
                (await personCache.GetAsync(ThrowingKeyNormalizer.InvalidKey, hideErrors: true, considerUow: considerUow)).ShouldBeNull();
                personCache.GetMany(keys, hideErrors: true, considerUow: considerUow).Single().Value.ShouldBeNull();
                (await personCache.GetManyAsync(keys, hideErrors: true, considerUow: considerUow)).Single().Value.ShouldBeNull();

                personCache.Set(ThrowingKeyNormalizer.InvalidKey, new PersonCacheItem("value"), hideErrors: true, considerUow: considerUow);
                await personCache.SetAsync(ThrowingKeyNormalizer.InvalidKey, new PersonCacheItem("value"), hideErrors: true, considerUow: considerUow);
                personCache.Remove(ThrowingKeyNormalizer.InvalidKey, hideErrors: true, considerUow: considerUow);
                await personCache.RemoveAsync(ThrowingKeyNormalizer.InvalidKey, hideErrors: true, considerUow: considerUow);
                personCache.RemoveMany(keys, hideErrors: true, considerUow: considerUow);
                await personCache.RemoveManyAsync(keys, hideErrors: true, considerUow: considerUow);

                await hybridCache.SetAsync(ThrowingKeyNormalizer.InvalidKey, new PersonCacheItem("value"), hideErrors: true, considerUow: considerUow);
                await hybridCache.RemoveAsync(ThrowingKeyNormalizer.InvalidKey, hideErrors: true, considerUow: considerUow);

                await uow.CompleteAsync();
            }
        }

        using (GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true))
        {
            await Should.ThrowAsync<ArgumentException>(() => personCache.RemoveAsync(ThrowingKeyNormalizer.InvalidKey, hideErrors: false, considerUow: true));
        }
    }

    [Fact]
    public async Task GetOrAddMany_Should_Ignore_Unrequested_Factory_Keys_Within_Uow()
    {
        var personCache = GetRequiredService<IDistributedCache<PersonCacheItem>>();
        var key = Guid.NewGuid().ToString();
        await personCache.SetAsync(key, new PersonCacheItem("old"));

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true))
        {
            await personCache.RemoveAsync(key, considerUow: true);

            var values = await personCache.GetOrAddManyAsync(
                new[] { key },
                missingKeys => Task.FromResult(new List<KeyValuePair<string, PersonCacheItem>>
                {
                    new(key, new PersonCacheItem("factory")),
                    new(ThrowingKeyNormalizer.InvalidKey, new PersonCacheItem("extra"))
                }),
                hideErrors: true,
                considerUow: true);

            values.Single().Value!.Name.ShouldBe("factory");

            await uow.RollbackAsync();
        }
    }

    private class ThrowingKeyNormalizer : DistributedCacheKeyNormalizer
    {
        public const string InvalidKey = "invalid-key";

        public ThrowingKeyNormalizer(ICurrentTenant currentTenant, IOptions<AbpDistributedCacheOptions> distributedCacheOptions)
            : base(currentTenant, distributedCacheOptions)
        {
        }

        public override string NormalizeKey(DistributedCacheKeyNormalizeArgs args)
        {
            if (args.Key == InvalidKey)
            {
                throw new ArgumentException("Invalid cache key.");
            }

            return base.NormalizeKey(args);
        }
    }
}

public class DistributedCache_Uow_Deferred_Error_Notification_Tests : AbpIntegratedTest<AbpCachingTestModule>
{
    private readonly TenantRecordingExceptionSubscriber _exceptionSubscriber = new();

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Replace(ServiceDescriptor.Singleton(typeof(IDistributedCache<,>), typeof(FailingRawItemsDistributedCache<,>)));
        services.AddSingleton<Volo.Abp.ExceptionHandling.IExceptionSubscriber>(_exceptionSubscriber);
    }

    [Fact]
    public async Task Deferred_SetMany_Error_Should_Be_Notified_In_The_Completing_Tenant()
    {
        var personCache = GetRequiredService<IDistributedCache<PersonCacheItem, string>>();
        var currentTenant = GetRequiredService<ICurrentTenant>();

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true))
        {
            using (currentTenant.Change(Guid.NewGuid()))
            {
                await personCache.SetManyAsync(
                    new[] { new KeyValuePair<string, PersonCacheItem>(Guid.NewGuid().ToString(), new PersonCacheItem("value")) },
                    hideErrors: true,
                    considerUow: true);
            }

            await uow.CompleteAsync();
        }

        _exceptionSubscriber.TenantIds.ShouldBe(new Guid?[] { null });
    }

    private class TenantRecordingExceptionSubscriber : Volo.Abp.ExceptionHandling.IExceptionSubscriber
    {
        public List<Guid?> TenantIds { get; } = new();

        public Task HandleAsync(Volo.Abp.ExceptionHandling.ExceptionNotificationContext context)
        {
            TenantIds.Add(AsyncLocalCurrentTenantAccessor.Instance.Current?.TenantId);
            return Task.CompletedTask;
        }
    }

    public class FailingRawItemsDistributedCache<TCacheItem, TCacheKey> : DistributedCache<TCacheItem, TCacheKey>
        where TCacheItem : class
        where TCacheKey : notnull
    {
        public FailingRawItemsDistributedCache(
            IOptions<AbpDistributedCacheOptions> distributedCacheOption,
            IDistributedCache cache,
            Volo.Abp.Threading.ICancellationTokenProvider cancellationTokenProvider,
            IDistributedCacheSerializer serializer,
            IDistributedCacheKeyNormalizer keyNormalizer,
            IServiceScopeFactory serviceScopeFactory,
            IUnitOfWorkManager unitOfWorkManager)
            : base(distributedCacheOption, cache, cancellationTokenProvider, serializer, keyNormalizer, serviceScopeFactory, unitOfWorkManager)
        {
        }

        protected override KeyValuePair<string, byte[]>[] ToRawCacheItems(KeyValuePair<TCacheKey, TCacheItem>[] items)
        {
            throw new InvalidOperationException("Raw cache items conversion failed.");
        }
    }
}
