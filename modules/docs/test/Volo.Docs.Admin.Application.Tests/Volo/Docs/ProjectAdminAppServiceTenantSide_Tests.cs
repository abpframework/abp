using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Claims;
using Volo.Docs.Admin.Projects;
using Xunit;

namespace Volo.Docs
{
    // Uses the real permission checker with a provider that grants every permission,
    // so only the multi-tenancy side of the Docs admin permissions decides the result.
    public class ProjectAdminAppServiceTenantSide_Tests : DocsAdminApplicationTestBase
    {
        protected override void AfterAddApplication(IServiceCollection services)
        {
            base.AfterAddApplication(services);
            services.Replace(ServiceDescriptor.Transient<IAuthorizationService, AbpAuthorizationService>());
            services.Replace(ServiceDescriptor.Transient<IAbpAuthorizationService, AbpAuthorizationService>());
            services.Replace(ServiceDescriptor.Transient<IMethodInvocationAuthorizationService, MethodInvocationAuthorizationService>());
            services.Replace(ServiceDescriptor.Transient<IPermissionChecker, PermissionChecker>());
            services.Configure<AbpPermissionOptions>(options => options.ValueProviders.Add<GrantAllPermissionValueProvider>());
        }

        [Fact]
        public async Task Host_Should_Manage_Projects()
        {
            using (ChangePrincipal(tenantId: null))
            {
                var result = await GetRequiredService<IProjectAdminAppService>().GetListAsync(new PagedAndSortedResultRequestDto());

                result.TotalCount.ShouldBeGreaterThan(0);
            }
        }

        [Fact]
        public async Task Tenant_Should_Not_Manage_Projects_Even_If_Granted()
        {
            using (ChangePrincipal(Guid.NewGuid()))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(async () =>
                    await GetRequiredService<IProjectAdminAppService>().GetListAsync(new PagedAndSortedResultRequestDto()));
            }
        }

        private IDisposable ChangePrincipal(Guid? tenantId)
        {
            var claims = new System.Collections.Generic.List<Claim>
            {
                new Claim(AbpClaimTypes.UserId, Guid.NewGuid().ToString())
            };

            if (tenantId.HasValue)
            {
                claims.Add(new Claim(AbpClaimTypes.TenantId, tenantId.Value.ToString()));
            }

            return GetRequiredService<ICurrentPrincipalAccessor>().Change(claims);
        }
    }

    public class GrantAllPermissionValueProvider : PermissionValueProvider, ITransientDependency
    {
        public override string Name => "GrantAll";

        public GrantAllPermissionValueProvider(IPermissionStore permissionStore)
            : base(permissionStore)
        {
        }

        public override Task<PermissionGrantResult> CheckAsync(PermissionValueCheckContext context)
        {
            return Task.FromResult(PermissionGrantResult.Granted);
        }

        public override Task<MultiplePermissionGrantResult> CheckAsync(PermissionValuesCheckContext context)
        {
            return Task.FromResult(new MultiplePermissionGrantResult(context.Permissions.Select(p => p.Name).ToArray(), PermissionGrantResult.Granted));
        }
    }
}
