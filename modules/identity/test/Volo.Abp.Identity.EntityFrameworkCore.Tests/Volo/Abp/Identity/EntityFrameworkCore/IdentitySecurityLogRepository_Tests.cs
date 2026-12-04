using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Guids;
using Volo.Abp.SecurityLog;
using Volo.Abp.Uow;
using Xunit;

namespace Volo.Abp.Identity.EntityFrameworkCore;

public class IdentitySecurityLogRepository_Tests : IdentitySecurityLogRepository_Tests<AbpIdentityEntityFrameworkCoreTestModule>
{
    private const string TableFieldPropertyAction = "Test-TableFieldProperty";

    [Fact]
    public async Task GetListAsync_Should_Return_Extra_Properties_Mapped_To_Table_Fields()
    {
        await InsertSecurityLogWithTableFieldPropertyAsync();

        var logs = await SecurityLogRepository.GetListAsync(action: TableFieldPropertyAction);

        logs.ShouldHaveSingleItem()
            .GetProperty<string>(AbpIdentityEntityFrameworkCoreTestModule.SecurityLogTableFieldPropertyName)
            .ShouldBe("Test-Value");
    }

    [Fact]
    public async Task GetListAsync_Should_Follow_The_Query_Tracking_Behavior_Of_The_DbContext()
    {
        await InsertSecurityLogWithTableFieldPropertyAsync();

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            var dbContext = await GetRequiredService<IDbContextProvider<IIdentityDbContext>>().GetDbContextAsync();
            dbContext.As<DbContext>().ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;

            await SecurityLogRepository.GetListAsync(action: TableFieldPropertyAction);

            dbContext.As<DbContext>().ChangeTracker.Entries<IdentitySecurityLog>().ShouldBeEmpty();

            await uow.CompleteAsync();
        }
    }

    [Fact]
    public async Task GetListAsync_Should_Not_Track_Entities_When_Repository_Tracking_Is_Disabled()
    {
        await InsertSecurityLogWithTableFieldPropertyAsync();

        using (var uow = GetRequiredService<IUnitOfWorkManager>().Begin())
        {
            using (SecurityLogRepository.DisableTracking())
            {
                await SecurityLogRepository.GetListAsync(action: TableFieldPropertyAction);
            }

            var dbContext = await GetRequiredService<IDbContextProvider<IIdentityDbContext>>().GetDbContextAsync();
            dbContext.As<DbContext>().ChangeTracker.Entries<IdentitySecurityLog>().ShouldBeEmpty();

            await uow.CompleteAsync();
        }
    }

    private async Task InsertSecurityLogWithTableFieldPropertyAsync()
    {
        var securityLogInfo = new SecurityLogInfo
        {
            ApplicationName = "Test-ApplicationName",
            Action = TableFieldPropertyAction,
            CreationTime = DateTime.Now
        };
        securityLogInfo.ExtraProperties[AbpIdentityEntityFrameworkCoreTestModule.SecurityLogTableFieldPropertyName] = "Test-Value";

        await SecurityLogRepository.InsertAsync(
            new IdentitySecurityLog(GetRequiredService<IGuidGenerator>(), securityLogInfo),
            autoSave: true
        );
    }
}
