using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;

namespace Volo.Abp.OpenIddict;

public class EfCoreOpenIddictDbConcurrencyExceptionHandler : IOpenIddictDbConcurrencyExceptionHandler, ITransientDependency
{
    public virtual Task HandleAsync(AbpDbConcurrencyException exception)
    {
        if (exception != null &&
            exception.InnerException is DbUpdateConcurrencyException updateConcurrencyException)
        {
            foreach (var entry in updateConcurrencyException.Entries)
            {
                try
                {
                    // Reset the state of the entity to prevents future calls to SaveChangesAsync() from failing.
                    entry.State = EntityState.Unchanged;
                }
                catch (ObjectDisposedException)
                {
                    // The unit of work of the failed save (like the one of a repository method called outside of a unit of work)
                    // is already disposed with its DbContext, so there is nothing to reset.
                }
            }
        }

        return Task.CompletedTask;
    }
}
