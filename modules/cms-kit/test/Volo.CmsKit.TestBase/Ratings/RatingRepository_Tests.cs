using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Modularity;
using Volo.Abp.MultiTenancy;
using Xunit;

namespace Volo.CmsKit.Ratings;

public abstract class RatingRepository_Tests<TStartupModule> : CmsKitTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly CmsKitTestData _cmsKitTestData;
    private readonly IRatingRepository _ratingRepository;

    public RatingRepository_Tests()
    {
        _cmsKitTestData = GetRequiredService<CmsKitTestData>();
        _ratingRepository = GetRequiredService<IRatingRepository>();
    }

    [Fact]
    public async Task GetCurrentUserRatingAsync()
    {
        var userRating = await _ratingRepository.GetCurrentUserRatingAsync(_cmsKitTestData.EntityType1,
            _cmsKitTestData.EntityId1, _cmsKitTestData.User1Id);

        userRating.ShouldNotBeNull();
        userRating.EntityId.ShouldBe(_cmsKitTestData.EntityId1);
        userRating.EntityType.ShouldBe(_cmsKitTestData.EntityType1);
        userRating.CreatorId.ShouldBe(_cmsKitTestData.User1Id);
    }

    [Fact]
    public async Task GetGroupedStarCountsAsync()
    {
        var list = await _ratingRepository.GetGroupedStarCountsAsync(_cmsKitTestData.EntityType1,
            _cmsKitTestData.EntityId1);

        list.ShouldNotBeNull();
    }

    [Fact]
    public async Task Should_Only_Count_The_Ratings_Of_The_Current_Tenant()
    {
        var currentTenant = GetRequiredService<ICurrentTenant>();
        var tenantId = Guid.NewGuid();
        var entityId = Guid.NewGuid().ToString();
        var userId = Guid.NewGuid();

        await WithUnitOfWorkAsync(async () =>
        {
            await _ratingRepository.InsertAsync(new Rating(Guid.NewGuid(), "TenantTest", entityId, 5, userId));

            using (currentTenant.Change(tenantId))
            {
                await _ratingRepository.InsertAsync(new Rating(Guid.NewGuid(), "TenantTest", entityId, 1, userId, tenantId));
                await _ratingRepository.InsertAsync(new Rating(Guid.NewGuid(), "TenantTest", entityId, 1, Guid.NewGuid(), tenantId));
            }
        });

        await WithUnitOfWorkAsync(async () =>
        {
            var hostCounts = await _ratingRepository.GetGroupedStarCountsAsync("TenantTest", entityId);
            hostCounts.Single().StarCount.ShouldBe((short)5);
            hostCounts.Single().Count.ShouldBe(1);
            (await _ratingRepository.GetCurrentUserRatingAsync("TenantTest", entityId, userId)).StarCount.ShouldBe((short)5);

            using (currentTenant.Change(tenantId))
            {
                var tenantCounts = await _ratingRepository.GetGroupedStarCountsAsync("TenantTest", entityId);
                tenantCounts.Single().StarCount.ShouldBe((short)1);
                tenantCounts.Single().Count.ShouldBe(2);
                (await _ratingRepository.GetCurrentUserRatingAsync("TenantTest", entityId, userId)).StarCount.ShouldBe((short)1);
            }

            using (currentTenant.Change(Guid.NewGuid()))
            {
                (await _ratingRepository.GetGroupedStarCountsAsync("TenantTest", entityId)).ShouldBeEmpty();
            }
        });
    }
}
