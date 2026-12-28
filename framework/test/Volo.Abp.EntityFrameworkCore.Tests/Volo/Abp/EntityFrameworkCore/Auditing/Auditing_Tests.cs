using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using Shouldly;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Events;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.TestApp;
using Volo.Abp.TestApp.Domain;
using Volo.Abp.TestApp.Testing;
using Xunit;

namespace Volo.Abp.EntityFrameworkCore.Auditing;

public class Auditing_Tests : Auditing_Tests<AbpEntityFrameworkCoreTestModule>
{
    protected IEntityChangeEventHelper EntityChangeEventHelper;

    protected override void AfterAddApplication(IServiceCollection services)
    {
        EntityChangeEventHelper = Substitute.For<IEntityChangeEventHelper>();
        services.Replace(ServiceDescriptor.Singleton(EntityChangeEventHelper));

        base.AfterAddApplication(services);
    }

    [Fact]
    public async Task Should_Not_Set_Modification_Properties_Of_Aggregate_Root_When_Disabled_And_Navigation_Changed()
    {
        CurrentUserId = Guid.NewGuid();

        var repository = GetRequiredService<IRepository<AppEntityWithNavigations, Guid>>();
        var entityId = Guid.NewGuid();

        await repository.InsertAsync(new AppEntityWithNavigations(entityId, "TestEntity"));

        await WithUnitOfWorkAsync(async () =>
        {
            var entity = await repository.GetAsync(entityId);
            entity.OneToMany = new List<AppEntityWithNavigationChildOneToMany>
            {
                new AppEntityWithNavigationChildOneToMany(Guid.NewGuid())
                {
                    AppEntityWithNavigationId = entityId,
                    ChildName = "ChildName"
                }
            };

            using (AuditPropertyScopeProvider.Disable(AuditPropertyTypes.Modification))
            {
                await repository.UpdateAsync(entity, autoSave: true);
            }
        });

        var updatedEntity = await repository.GetAsync(entityId);

        updatedEntity.OneToMany.Count.ShouldBe(1);
        updatedEntity.LastModificationTime.ShouldBeNull();
        updatedEntity.LastModifierId.ShouldBeNull();

        await WithUnitOfWorkAsync(async () =>
        {
            var entity = await repository.GetAsync(entityId);
            entity.OneToMany.Add(new AppEntityWithNavigationChildOneToMany(Guid.NewGuid())
            {
                AppEntityWithNavigationId = entityId,
                ChildName = "ChildName2"
            });

            await repository.UpdateAsync(entity, autoSave: true);
        });

        updatedEntity = await repository.GetAsync(entityId);

        updatedEntity.OneToMany.Count.ShouldBe(2);
        updatedEntity.LastModificationTime.ShouldNotBeNull();
        updatedEntity.LastModifierId.ShouldBe(CurrentUserId);
    }

    [Fact]
    public async Task Should_Set_Modification_Properties_After_The_Disabled_Scope_In_The_Same_UnitOfWork()
    {
        CurrentUserId = Guid.NewGuid();

        await WithUnitOfWorkAsync(async () =>
        {
            var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);
            douglas.Age++;

            using (AuditPropertyScopeProvider.Disable(AuditPropertyTypes.Modification))
            {
                await PersonRepository.UpdateAsync(douglas, autoSave: true);
            }

            douglas.LastModificationTime.ShouldBeNull();
            douglas.LastModifierId.ShouldBeNull();

            douglas.Age++;
            await PersonRepository.UpdateAsync(douglas);
        });

        var updatedDouglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);

        updatedDouglas.LastModificationTime.ShouldNotBeNull();
        updatedDouglas.LastModifierId.ShouldBe(CurrentUserId);
    }

    [Fact]
    public async Task Should_Not_Set_Modification_If_Properties_Generated_By_Database()
    {
        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);
            douglas.LastActiveTime = DateTime.Now;
        }));

        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

            douglas.ShouldNotBeNull();
            douglas.LastModificationTime.ShouldBeNull();
            douglas.LastModifierId.ShouldBeNull();
        }));
    }

    [Fact]
    public async Task Should_Set_Modification_If_Properties_Changed_With_Default_Value()
    {
        var date = DateTime.Parse("2022-01-01");
        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);
            douglas.HasDefaultValue = date;
        }));

        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

            douglas.ShouldNotBeNull();
            douglas.HasDefaultValue.ShouldBe(date);
            douglas.LastModificationTime.ShouldNotBeNull();
            douglas.LastModificationTime.Value.ShouldBeLessThanOrEqualTo(Clock.Now);
            douglas.LastModifierId.ShouldBe(CurrentUserId);
        }));
    }

    [Fact]
    public async Task Should_Set_Modification_If_Properties_Not_Generated_By_Database()
    {
        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);
            douglas.LastActiveTime = DateTime.Now;
            douglas.Age = 100;
        }));

        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

            douglas.ShouldNotBeNull();
            douglas.LastModificationTime.ShouldNotBeNull();
            douglas.LastModificationTime.Value.ShouldBeLessThanOrEqualTo(Clock.Now);
            douglas.LastModifierId.ShouldBe(CurrentUserId);
        }));
    }

    [Fact]
    public async Task Should_Set_Modification_If_Complex_Properties_Changed()
    {
        var city = Guid.NewGuid().ToString();

        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);
            douglas.ContactInformation ??= new PersonContactInformation();
            douglas.ContactInformation.Location.City = city;
        }));

        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

            douglas.ShouldNotBeNull();
            douglas.ContactInformation.ShouldNotBeNull();
            douglas.ContactInformation!.Location.City.ShouldBe(city);
            douglas.LastModificationTime.ShouldNotBeNull();
            douglas.LastModificationTime.Value.ShouldBeLessThanOrEqualTo(Clock.Now);
            douglas.LastModifierId.ShouldBe(CurrentUserId);
        }));

        EntityChangeEventHelper.Received().PublishEntityUpdatedEvent(Arg.Any<object>());
    }

    [Fact]
    public async Task Should_Not_Set_Modification_If_Properties_HasDisableAuditing_UpdateModificationProps()
    {
        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);
            douglas.DisableAuditingUpdateModificationPropsProperty = Guid.NewGuid().ToString();
        }));

        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

            douglas.ShouldNotBeNull();
            douglas.LastModificationTime.ShouldBeNull();
            douglas.LastModifierId.ShouldBeNull();
        }));

        EntityChangeEventHelper.Received().PublishEntityUpdatedEvent(Arg.Any<object>());
    }

    [Fact]
    public async Task Should_Not_Set_Modification_If_ComplexProperties_HasDisableAuditing_UpdateModificationProps()
    {
        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);
            douglas.ContactInformation ??= new PersonContactInformation();
            douglas.ContactInformation.DisableAuditingUpdateModificationPropsProperty = Guid.NewGuid().ToString();
        }));

        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

            douglas.ShouldNotBeNull();
            douglas.LastModificationTime.ShouldBeNull();
            douglas.LastModifierId.ShouldBeNull();
        }));

        EntityChangeEventHelper.Received().PublishEntityUpdatedEvent(Arg.Any<object>());
    }

    [Fact]
    public async Task Should_Not_Set_Modification_If_Nested_ComplexProperties_HasDisableAuditing_UpdateModificationProps()
    {
        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);
            douglas.ContactInformation ??= new PersonContactInformation();
            douglas.ContactInformation.Location.DisableAuditingUpdateModificationPropsProperty = Guid.NewGuid().ToString();
        }));

        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

            douglas.ShouldNotBeNull();
            douglas.LastModificationTime.ShouldBeNull();
            douglas.LastModifierId.ShouldBeNull();
        }));

        EntityChangeEventHelper.Received().PublishEntityUpdatedEvent(Arg.Any<object>());
    }

    [Fact]
    public async Task Should_Not_PublishEntityEvent_If_Properties_HasDisableAuditing_PublishEntityEventProperty()
    {
        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);
            douglas.DisableAuditingPublishEntityEventProperty = Guid.NewGuid().ToString();
        }));

        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

            douglas.ShouldNotBeNull();
            douglas.LastModificationTime.ShouldNotBeNull();
        }));

        EntityChangeEventHelper.DidNotReceive().PublishEntityUpdatedEvent(Arg.Any<object>());
    }

    [Fact]
    public async Task Should_Not_PublishEntityEvent_If_ComplexProperties_HasDisableAuditing_PublishEntityEventProperty()
    {
        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);
            douglas.ContactInformation ??= new PersonContactInformation();
            douglas.ContactInformation.DisableAuditingPublishEntityEventProperty = Guid.NewGuid().ToString();
        }));

        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

            douglas.ShouldNotBeNull();
            douglas.LastModificationTime.ShouldNotBeNull();
        }));

        EntityChangeEventHelper.DidNotReceive().PublishEntityUpdatedEvent(Arg.Any<object>());
    }

    [Fact]
    public async Task Should_Not_PublishEntityEvent_If_Nested_ComplexProperties_HasDisableAuditing_PublishEntityEventProperty()
    {
        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);
            douglas.ContactInformation ??= new PersonContactInformation();
            douglas.ContactInformation.Location.DisableAuditingPublishEntityEventProperty = Guid.NewGuid().ToString();
        }));

        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

            douglas.ShouldNotBeNull();
            douglas.LastModificationTime.ShouldNotBeNull();
        }));

        EntityChangeEventHelper.DidNotReceive().PublishEntityUpdatedEvent(Arg.Any<object>());
    }


    [Fact]
    public async Task Should_Set_Modification_And_PublishEntityEvent_If_Properties_HasDisableAuditing()
    {
        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);
            douglas.DisableAuditingProperty = Guid.NewGuid().ToString();
        }));

        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

            douglas.ShouldNotBeNull();
            douglas.LastModificationTime.ShouldNotBeNull();
        }));

        EntityChangeEventHelper.Received().PublishEntityUpdatedEvent(Arg.Any<object>());
    }

    [Fact]
    public async Task Should_Set_Modification_And_PublishEntityEvent_If_ComplexProperties_HasDisableAuditing()
    {
        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);
            douglas.ContactInformation ??= new PersonContactInformation();
            douglas.ContactInformation.DisableAuditingProperty = Guid.NewGuid().ToString();
        }));

        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

            douglas.ShouldNotBeNull();
            douglas.LastModificationTime.ShouldNotBeNull();
        }));

        EntityChangeEventHelper.Received().PublishEntityUpdatedEvent(Arg.Any<object>());
    }

    [Fact]
    public async Task Should_Set_Modification_And_PublishEntityEvent_If_Nested_ComplexProperties_HasDisableAuditing()
    {
        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);
            douglas.ContactInformation ??= new PersonContactInformation();
            douglas.ContactInformation.Location.DisableAuditingProperty = Guid.NewGuid().ToString();
        }));

        await WithUnitOfWorkAsync((async () =>
        {
            var douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

            douglas.ShouldNotBeNull();
            douglas.LastModificationTime.ShouldNotBeNull();
        }));

        EntityChangeEventHelper.Received().PublishEntityUpdatedEvent(Arg.Any<object>());
    }
}
