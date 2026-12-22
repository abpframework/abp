using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.Domain.Repositories.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.ObjectExtending;

namespace Volo.Abp.Identity.EntityFrameworkCore;

public class EfCoreIdentitySecurityLogRepository : EfCoreRepository<IIdentityDbContext, IdentitySecurityLog, Guid>, IIdentitySecurityLogRepository
{
    public EfCoreIdentitySecurityLogRepository(IDbContextProvider<IIdentityDbContext> dbContextProvider)
        : base(dbContextProvider)
    {

    }

    public virtual async Task<List<IdentitySecurityLog>> GetListAsync(
        string sorting = null,
        int maxResultCount = int.MaxValue,
        int skipCount = 0,
        DateTime? startTime = null,
        DateTime? endTime = null,
        string applicationName = null,
        string identity = null,
        string action = null,
        Guid? userId = null,
        string userName = null,
        string clientId = null,
        string correlationId = null,
        string clientIpAddress = null,
        bool includeDetails = false,
        CancellationToken cancellationToken = default)
    {
        cancellationToken = GetCancellationToken(cancellationToken);

        var query = await GetListQueryAsync(
            startTime,
            endTime,
            applicationName,
            identity,
            action,
            userId,
            userName,
            clientId,
            correlationId,
            clientIpAddress,
            cancellationToken
        );

        return await query.OrderBy(sorting.IsNullOrWhiteSpace() ? $"{nameof(IdentitySecurityLog.CreationTime)} desc" : sorting)
            .PageBy(skipCount, maxResultCount)
            .ToListAsync(cancellationToken);
    }

    public virtual async Task<long> GetCountAsync(
        DateTime? startTime = null,
        DateTime? endTime = null,
        string applicationName = null,
        string identity = null,
        string action = null,
        Guid? userId = null,
        string userName = null,
        string clientId = null,
        string correlationId = null,
        string clientIpAddress = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken = GetCancellationToken(cancellationToken);

        var query = await GetListQueryAsync(
            startTime,
            endTime,
            applicationName,
            identity,
            action,
            userId,
            userName,
            clientId,
            correlationId,
            clientIpAddress,
            cancellationToken
        );

        return await query.LongCountAsync(cancellationToken);
    }

    public virtual async Task<IdentitySecurityLog> GetByUserIdAsync(Guid id, Guid userId, bool includeDetails = false, CancellationToken cancellationToken = default)
    {
        return await (await GetDbSetAsync())
            .OrderBy(x => x.Id)
            .FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, GetCancellationToken(cancellationToken));
    }

    protected virtual async Task<IQueryable<IdentitySecurityLog>> GetListQueryAsync(
          DateTime? startTime = null,
          DateTime? endTime = null,
          string applicationName = null,
          string identity = null,
          string action = null,
          Guid? userId = null,
          string userName = null,
          string clientId = null,
          string correlationId = null,
          string clientIpAddress = null,
          CancellationToken cancellationToken = default)
    {
        IQueryable<IdentitySecurityLog> query = await GetDbSetAsync();
        if (!ShouldTrackingEntityChange() || !HasExtraPropertiesMappedToTableFields())
        {
            query = query.AsNoTracking();
        }

        return query
            .WhereIf(startTime.HasValue, securityLog => securityLog.CreationTime >= startTime.Value)
            .WhereIf(endTime.HasValue, securityLog => securityLog.CreationTime < endTime.Value.AddDays(1).Date)
            .WhereIf(!applicationName.IsNullOrWhiteSpace(), securityLog => securityLog.ApplicationName == applicationName)
            .WhereIf(!identity.IsNullOrWhiteSpace(), securityLog => securityLog.Identity == identity)
            .WhereIf(!action.IsNullOrWhiteSpace(), securityLog => securityLog.Action == action)
            .WhereIf(userId.HasValue, securityLog => securityLog.UserId == userId)
            .WhereIf(!userName.IsNullOrWhiteSpace(), securityLog => securityLog.UserName == userName)
            .WhereIf(!clientId.IsNullOrWhiteSpace(), securityLog => securityLog.ClientId == clientId)
            .WhereIf(!correlationId.IsNullOrWhiteSpace(), securityLog => securityLog.CorrelationId == correlationId)
            .WhereIf(!clientIpAddress.IsNullOrWhiteSpace(), securityLog => securityLog.ClientIpAddress == clientIpAddress);
    }

    protected virtual bool HasExtraPropertiesMappedToTableFields()
    {
        // Values of the extra properties mapped to table fields are only filled into ExtraProperties for tracked entities.
        return ObjectExtensionManager.Instance
            .GetOrNull<IdentitySecurityLog>()?
            .GetProperties()
            .Any(property => property.IsMappedToFieldForEfCore()) == true;
    }
}
