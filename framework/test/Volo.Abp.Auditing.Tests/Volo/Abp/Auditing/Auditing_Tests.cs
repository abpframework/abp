using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using Shouldly;
using Volo.Abp.Auditing.App.Entities;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;
using Xunit;

namespace Volo.Abp.Auditing;

public class Auditing_Tests : AbpAuditingTestBase
{
    protected IAuditingStore AuditingStore;
    private IAuditingManager _auditingManager;
    private IUnitOfWorkManager _unitOfWorkManager;

    public Auditing_Tests()
    {
        _auditingManager = GetRequiredService<IAuditingManager>();
        _unitOfWorkManager = GetRequiredService<IUnitOfWorkManager>();
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        AuditingStore = Substitute.For<IAuditingStore>();
        services.Replace(ServiceDescriptor.Singleton(AuditingStore));
    }

    [Fact]
    public async Task Should_Write_AuditLog_For_Classes_That_Implement_IAuditingEnabled_With_Containing_Scope()
    {
        var myAuditedObject1 = GetRequiredService<MyAuditedObject1>();

        using (var scope = _auditingManager.BeginScope())
        {
            await myAuditedObject1.DoItAsync(new InputObject { Value1 = "forty-two", Value2 = 42 });
            await scope.SaveAsync();
        }

        await AuditingStore.Received().SaveAsync(Arg.Any<AuditLogInfo>());
    }

    [Fact]
    public async Task Should_Write_AuditLog_For_Classes_That_Implement_IAuditingEnabled_Without_An_Explicit_Scope()
    {
        var myAuditedObject1 = GetRequiredService<MyAuditedObject1>();

        await myAuditedObject1.DoItAsync(new InputObject { Value1 = "forty-two", Value2 = 42 });

        await AuditingStore.Received().SaveAsync(Arg.Any<AuditLogInfo>());
    }

    [Fact]
    public async Task Should_Not_Write_AuditLog_For_Classes_With_IntegrationService_Attribute()
    {
        var myAuditedObject1 = GetRequiredService<MyNotAuditedIntegrationService1>();

        await myAuditedObject1.DoItAsync(new InputObject { Value1 = "forty-two", Value2 = 42 });

        await AuditingStore.DidNotReceive().SaveAsync(Arg.Any<AuditLogInfo>());
    }

    public interface IMyAuditedObject : ITransientDependency, IAuditingEnabled
    {

    }

    public class MyAuditedObject1 : IMyAuditedObject
    {
        public virtual Task<ResultObject> DoItAsync(InputObject inputObject)
        {
            return Task.FromResult(new ResultObject
            {
                Value1 = inputObject.Value1 + "-result",
                Value2 = inputObject.Value2 + 1
            });
        }
    }

    /* Integration services should not be audited by default */
    [IntegrationService]
    public class MyNotAuditedIntegrationService1 : IMyAuditedObject
    {
        public virtual Task<ResultObject> DoItAsync(InputObject inputObject)
        {
            return Task.FromResult(new ResultObject
            {
                Value1 = inputObject.Value1 + "-result",
                Value2 = inputObject.Value2 + 1
            });
        }
    }

    public class ResultObject
    {
        public string Value1 { get; set; }

        public int Value2 { get; set; }
    }

    public class InputObject
    {
        public string Value1 { get; set; }

        public int Value2 { get; set; }
    }

    [Fact]
    public virtual async Task Should_Write_AuditLog_For_Entity_That_Has_Audited_Attribute()
    {
        using (var scope = _auditingManager.BeginScope())
        {
            var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithAudited, Guid>>();
            await repository.InsertAsync(new AppEntityWithAudited(Guid.NewGuid(), "test name"));
            await scope.SaveAsync();
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Any<AuditLogInfo>());
#pragma warning restore 4014
    }

    [Fact]
    public virtual async Task Should_Not_Write_AuditLog_For_Property_That_Has_DisableAuditing_Attribute()
    {
        using (var scope = _auditingManager.BeginScope())
        {
            var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithAuditedAndPropertyHasDisableAuditing, Guid>>();
            await repository.InsertAsync(new AppEntityWithAuditedAndPropertyHasDisableAuditing(Guid.NewGuid(), "test name", "test name2"));
            await scope.SaveAsync();
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x =>
            x.EntityChanges.Count == 1 &&
            !(x.EntityChanges[0].PropertyChanges.Any(p =>
                p.PropertyName == nameof(AppEntityWithDisableAuditingAndPropertyHasAudited.Name2)))));
#pragma warning restore 4014
    }

    [Fact]
    public virtual async Task Should_Not_Write_AuditLog_For_Overridden_Property_That_Has_DisableAuditing_Attribute()
    {
        using (var scope = _auditingManager.BeginScope())
        {
            var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithOverriddenDisableAuditingProperty, Guid>>();
            await repository.InsertAsync(new AppEntityWithOverriddenDisableAuditingProperty(Guid.NewGuid(), "test name", "secret value"));
            await scope.SaveAsync();
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x =>
            x.EntityChanges.Count == 1 &&
            x.EntityChanges[0].PropertyChanges.Any(p => p.PropertyName == nameof(AppEntityWithOverriddenDisableAuditingProperty.Name)) &&
            !x.EntityChanges[0].PropertyChanges.Any(p => p.PropertyName == nameof(AppEntityWithOverriddenDisableAuditingProperty.Secret))));
#pragma warning restore 4014
    }

    [Fact]
    public virtual async Task Should_Write_AuditLog_For_Overridden_Audited_Property_Of_An_Entity_With_DisableAuditing()
    {
        using (var scope = _auditingManager.BeginScope())
        {
            var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithOverriddenAuditedProperty, Guid>>();
            await repository.InsertAsync(new AppEntityWithOverriddenAuditedProperty(Guid.NewGuid(), "test name", "other value"));
            await scope.SaveAsync();
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x =>
            x.EntityChanges.Count == 1 &&
            x.EntityChanges[0].PropertyChanges.Any(p => p.PropertyName == nameof(AppEntityWithOverriddenAuditedProperty.Name)) &&
            !x.EntityChanges[0].PropertyChanges.Any(p => p.PropertyName == nameof(AppEntityWithOverriddenAuditedProperty.Other))));
#pragma warning restore 4014
    }

    [Fact]
    public virtual async Task Should_Not_Write_AuditLog_For_Entity_That_Has_DisableAuditing_Attribute()
    {
        using (var scope = _auditingManager.BeginScope())
        {
            var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithDisableAuditing, Guid>>();
            await repository.InsertAsync(new AppEntityWithDisableAuditing(Guid.NewGuid(), "test name"));
            await scope.SaveAsync();
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(a => !a.EntityChanges.Any()));
#pragma warning restore 4014
    }

    [Fact]
    public virtual async Task Should_Write_AuditLog_For_Entity_That_Meet_Selectors()
    {
        using (var scope = _auditingManager.BeginScope())
        {
            var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithSelector, Guid>>();
            await repository.InsertAsync(new AppEntityWithSelector(Guid.NewGuid(), "test name"));
            await scope.SaveAsync();
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Any<AuditLogInfo>());
#pragma warning restore 4014
    }

    [Fact]
    public virtual async Task Should_Write_AuditLog_For_Entity_That_Property_Has_Audited_Attribute()
    {
        using (var scope = _auditingManager.BeginScope())
        {
            var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithPropertyHasAudited, Guid>>();
            await repository.InsertAsync(new AppEntityWithPropertyHasAudited(Guid.NewGuid(), "test name"));
            await scope.SaveAsync();
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Any<AuditLogInfo>());
#pragma warning restore 4014
    }

    [Fact]
    public virtual async Task Should_Write_AuditLog_For_Entity_That_Property_Has_Audited_Attribute_Even_Entity_Has_DisableAuditing_Attribute()
    {
        using (var scope = _auditingManager.BeginScope())
        {
            var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithDisableAuditingAndPropertyHasAudited, Guid>>();
            await repository.InsertAsync(new AppEntityWithDisableAuditingAndPropertyHasAudited(Guid.NewGuid(), "test name", "test name2", "test name3"));
            await scope.SaveAsync();
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x =>
            x.EntityChanges.Count == 1 && x.EntityChanges[0].PropertyChanges.Count == 2 &&
            x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithDisableAuditingAndPropertyHasAudited.Name) &&
            x.EntityChanges[0].PropertyChanges[1].PropertyName == nameof(AppEntityWithDisableAuditingAndPropertyHasAudited.Name3)));
#pragma warning restore 4014
    }

    [Fact]
    public virtual async Task Should_Write_AuditLog_For_Entity_That_Property_Has_Audited_Attribute_And_Has_Changed_Even_Entity_Has_DisableAuditing_Attribute()
    {
        var entityId = Guid.NewGuid();
        var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithDisableAuditingAndPropertyHasAudited, Guid>>();
        await repository.InsertAsync(new AppEntityWithDisableAuditingAndPropertyHasAudited(entityId, "test name", "test name2", "test name3"));

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);
                entity.Name = "new name1";

                await repository.UpdateAsync(entity);

                await uow.CompleteAsync();
            }

            await scope.SaveAsync();
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x =>
            x.EntityChanges.Count == 1 && x.EntityChanges[0].PropertyChanges.Count == 1 &&
            x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithDisableAuditingAndPropertyHasAudited.Name)));
#pragma warning restore 4014
    }

    [Fact]
    public virtual async Task Should_Write_AuditLog_If_There_No_Action_And_No_EntityChanges()
    {
        using (var scope = _auditingManager.BeginScope())
        {
            await scope.SaveAsync();
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Any<AuditLogInfo>());
#pragma warning restore 4014
    }

    private static List<string> GetBaseAuditPropertyNames()
    {
        return new List<string>
            {
                nameof(IHasCreationTime.CreationTime),
                nameof(IMustHaveCreator.CreatorId),
                nameof(IHasModificationTime.LastModificationTime),
                nameof(IModificationAuditedObject.LastModifierId),
                nameof(ISoftDelete.IsDeleted),
                nameof(IHasDeletionTime.DeletionTime),
                nameof(IDeletionAuditedObject.DeleterId)
            };
    }

    [Fact]
    public virtual async Task Should_Write_AuditLog_Ignoring_Base_Auditing_Properties_For_Entity_That_Has_Audited_Attribute()
    {
        using (var scope = _auditingManager.BeginScope())
        {
            var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppFullAuditedEntityWithAudited, Guid>>();
            await repository.InsertAsync(new AppFullAuditedEntityWithAudited(Guid.NewGuid(), "test name"));
            await scope.SaveAsync();
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1
                                                                      && x.EntityChanges[0].PropertyChanges.Any(y =>
                                                                          !GetBaseAuditPropertyNames().Contains(y.PropertyName))));
#pragma warning restore 4014
    }

    [Fact]
    public virtual async Task Should_Write_AuditLog_Including_Custom_Base_Auditing_Properties_For_Entity_That_Has_Audited_Attribute()
    {
        using (var scope = _auditingManager.BeginScope())
        {
            var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithAuditedAndHasCustomAuditingProperties, Guid>>();
            await repository.InsertAsync(new AppEntityWithAuditedAndHasCustomAuditingProperties(Guid.NewGuid())
            {
                CreationTime = DateTime.Now,
                CreatorId = Guid.NewGuid(),
                LastModificationTime = DateTime.Now,
                LastModifierId = Guid.NewGuid(),
                IsDeleted = true,
                DeletionTime = DateTime.Now,
                DeleterId = Guid.NewGuid()
            });
            await scope.SaveAsync();
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1
                                                                      && x.EntityChanges[0].PropertyChanges
                                                                          .Where(y => y.PropertyName != nameof(AppEntityWithAuditedAndHasCustomAuditingProperties
                                                                              .ExtraProperties))
                                                                          .All(y => GetBaseAuditPropertyNames().Contains(y.PropertyName))));
#pragma warning restore 4014
    }

    [Fact]
    public virtual async Task Should_Write_AuditLog_Without_ExtraPropertyDictionary()
    {
        var entityId = Guid.NewGuid();
        var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithAudited, Guid>>();
        var appEntityWithAudited = new AppEntityWithAudited(entityId, "test name");
        appEntityWithAudited.SetProperty("No", 123456);
        await repository.InsertAsync(appEntityWithAudited);

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);
                entity.Name = "new test name";

                await repository.UpdateAsync(entity);

                await uow.CompleteAsync();
            }

            await scope.SaveAsync();
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1
                                                                      && x.EntityChanges[0].PropertyChanges.Count == 1
                                                                      && x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithAudited.Name)));
#pragma warning restore 4014
    }


    [Fact]
    public virtual async Task Should_Write_AuditLog_For_Soft_Deleted_Entity()
    {
        var entity = new AppEntityWithSoftDelete(Guid.NewGuid(), "test name");
        var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithSoftDelete, Guid>>();
        await repository.InsertAsync(entity);

        using (var scope = _auditingManager.BeginScope())
        {
            await repository.DeleteAsync(entity.Id);
            await scope.SaveAsync();
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1 &&
                                                                      x.EntityChanges[0].ChangeType == EntityChangeType.Deleted &&
                                                                      x.EntityChanges[0].PropertyChanges.Count == 0));
#pragma warning restore 4014

    }

    [Fact]
    public virtual async Task Should_Write_AuditLog_For_ValueObject_Entity()
    {
        var entityId = Guid.NewGuid();
        var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithValueObject, Guid>>();
        await repository.InsertAsync(new AppEntityWithValueObject(entityId, "test name", new AppEntityWithValueObjectAddress("USA")));

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);
                entity.Name = "test name 2";
                entity.AppEntityWithValueObjectAddress = new AppEntityWithValueObjectAddress("England");

                await repository.UpdateAsync(entity);

                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 3 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithValueObject).FullName &&
                                                                     x.EntityChanges[1].ChangeType == EntityChangeType.Created &&
                                                                     x.EntityChanges[1].EntityTypeFullName == typeof(AppEntityWithValueObjectAddress).FullName &&
                                                                     x.EntityChanges[2].ChangeType == EntityChangeType.Deleted &&
                                                                     x.EntityChanges[2].EntityTypeFullName == typeof(AppEntityWithValueObjectAddress).FullName));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.AppEntityWithValueObjectAddress.Country = "Germany";

                await repository.UpdateAsync(entity);
                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 2 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithValueObject).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithValueObject.AppEntityWithValueObjectAddress) &&

                                                                     x.EntityChanges[1].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[1].EntityTypeFullName == typeof(AppEntityWithValueObjectAddress).FullName &&
                                                                     x.EntityChanges[1].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[1].PropertyChanges[0].PropertyName == nameof(AppEntityWithValueObjectAddress.Country) &&
                                                                     x.EntityChanges[1].PropertyChanges[0].OriginalValue == "\"England\"" &&
                                                                     x.EntityChanges[1].PropertyChanges[0].NewValue == "\"Germany\""));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.AppEntityWithValueObjectAddress = null;

                await repository.UpdateAsync(entity);
                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 2 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithValueObject).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithValueObject.AppEntityWithValueObjectAddress) &&

                                                                     x.EntityChanges[1].ChangeType == EntityChangeType.Deleted &&
                                                                     x.EntityChanges[1].EntityTypeFullName == typeof(AppEntityWithValueObjectAddress).FullName &&
                                                                     x.EntityChanges[1].PropertyChanges.Count == 2 &&
                                                                     x.EntityChanges[1].PropertyChanges.All(p => p.NewValue == null)));
#pragma warning restore 4014
    }

    [Fact]
    public virtual async Task Should_Write_AuditLog_For_Navigation_Changes()
    {
        var entityId = Guid.NewGuid();
        var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithNavigations, Guid>>();
        await repository.InsertAsync(new AppEntityWithNavigations(entityId, "test name"));

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.FullName = "test full name";

                await repository.UpdateAsync(entity);

                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithNavigations).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[0].PropertyChanges[0].OriginalValue == "\"test name\"" &&
                                                                     x.EntityChanges[0].PropertyChanges[0].NewValue == "\"test full name\"" &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithNavigations.FullName) &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyTypeFullName == typeof(string).FullName));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.OneToOne = new AppEntityWithNavigationChildOneToOne
                {
                    ChildName = "ChildName"
                };

                await repository.UpdateAsync(entity);

                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 2 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Created &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithNavigationChildOneToOne).FullName &&
                                                                     x.EntityChanges[1].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[1].EntityTypeFullName == typeof(AppEntityWithNavigations).FullName &&
                                                                     x.EntityChanges[1].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[1].PropertyChanges[0].PropertyName == nameof(AppEntityWithNavigations.OneToOne) &&
                                                                     x.EntityChanges[1].PropertyChanges[0].PropertyTypeFullName == typeof(AppEntityWithNavigationChildOneToOne).FullName &&
                                                                     x.EntityChanges[1].PropertyChanges[0].OriginalValue == null &&
                                                                     x.EntityChanges[1].PropertyChanges[0].NewValue == entityId.ToString()));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.OneToOne = null;

                await repository.UpdateAsync(entity);

                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 2 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Deleted &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithNavigationChildOneToOne).FullName &&
                                                                     x.EntityChanges[1].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[1].EntityTypeFullName == typeof(AppEntityWithNavigations).FullName &&
                                                                     x.EntityChanges[1].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[1].PropertyChanges[0].PropertyName == nameof(AppEntityWithNavigations.OneToOne) &&
                                                                     x.EntityChanges[1].PropertyChanges[0].PropertyTypeFullName == typeof(AppEntityWithNavigationChildOneToOne).FullName &&
                                                                     x.EntityChanges[1].PropertyChanges[0].OriginalValue == entityId.ToString() &&
                                                                     x.EntityChanges[1].PropertyChanges[0].NewValue == null));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014

        var oneToManyId = "";
        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.OneToMany = new List<AppEntityWithNavigationChildOneToMany>()
                {
                    new AppEntityWithNavigationChildOneToMany
                    {
                        AppEntityWithNavigationId = entity.Id,
                        ChildName = "ChildName1"
                    }
                };

                await repository.UpdateAsync(entity);
                await uow.CompleteAsync();
                await scope.SaveAsync();

                oneToManyId = entity.OneToMany.First().Id.ToString();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 2 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Created &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithNavigationChildOneToMany).FullName &&
                                                                     x.EntityChanges[1].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[1].EntityTypeFullName == typeof(AppEntityWithNavigations).FullName &&
                                                                     x.EntityChanges[1].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[1].PropertyChanges[0].PropertyName == nameof(AppEntityWithNavigations.OneToMany) &&
                                                                     x.EntityChanges[1].PropertyChanges[0].PropertyTypeFullName == typeof(List<AppEntityWithNavigationChildOneToMany>).FullName &&
                                                                     x.EntityChanges[1].PropertyChanges[0].OriginalValue == null &&
                                                                     x.EntityChanges[1].PropertyChanges[0].NewValue == $"[\"{oneToManyId}\"]"));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014

        var newOneToManyId = "";
        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.OneToMany.Add(new AppEntityWithNavigationChildOneToMany
                {
                    AppEntityWithNavigationId = entity.Id,
                    ChildName = "ChildName2"
                });

                await repository.UpdateAsync(entity);
                await uow.CompleteAsync();
                await scope.SaveAsync();

                newOneToManyId = JsonSerializer.Serialize(entity.OneToMany.Select(x => x.Id).ToList());
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 2 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Created &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithNavigationChildOneToMany).FullName &&
                                                                     x.EntityChanges[1].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[1].EntityTypeFullName == typeof(AppEntityWithNavigations).FullName &&
                                                                     x.EntityChanges[1].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[1].PropertyChanges[0].PropertyName == nameof(AppEntityWithNavigations.OneToMany) &&
                                                                     x.EntityChanges[1].PropertyChanges[0].PropertyTypeFullName == typeof(List<AppEntityWithNavigationChildOneToMany>).FullName &&
                                                                     x.EntityChanges[1].PropertyChanges[0].OriginalValue == $"[\"{oneToManyId}\"]" &&
                                                                     x.EntityChanges[1].PropertyChanges[0].NewValue == newOneToManyId));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                newOneToManyId = JsonSerializer.Serialize(entity.OneToMany.Select(x => x.Id).ToList());

                entity.OneToMany = null;

                await repository.UpdateAsync(entity);
                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 3 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Deleted &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithNavigationChildOneToMany).FullName &&
                                                                     x.EntityChanges[1].ChangeType == EntityChangeType.Deleted &&
                                                                     x.EntityChanges[1].EntityTypeFullName == typeof(AppEntityWithNavigationChildOneToMany).FullName &&
                                                                     x.EntityChanges[2].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[2].EntityTypeFullName == typeof(AppEntityWithNavigations).FullName &&
                                                                     x.EntityChanges[2].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[2].PropertyChanges[0].PropertyName == nameof(AppEntityWithNavigations.OneToMany) &&
                                                                     x.EntityChanges[2].PropertyChanges[0].PropertyTypeFullName == typeof(List<AppEntityWithNavigationChildOneToMany>).FullName &&
                                                                     x.EntityChanges[2].PropertyChanges[0].OriginalValue == newOneToManyId &&
                                                                     x.EntityChanges[2].PropertyChanges[0].NewValue == null));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014

        var manyToManyId = "";
        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.ManyToMany = new List<AppEntityWithNavigationChildManyToMany>()
                {
                    new AppEntityWithNavigationChildManyToMany
                    {
                        ChildName = "ChildName1"
                    }
                };

                await repository.UpdateAsync(entity);
                await uow.CompleteAsync();
                await scope.SaveAsync();

                manyToManyId = entity.ManyToMany.First().Id.ToString();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 2 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Created &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithNavigationChildManyToMany).FullName &&
                                                                     x.EntityChanges[1].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[1].EntityTypeFullName == typeof(AppEntityWithNavigations).FullName &&
                                                                     x.EntityChanges[1].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[1].PropertyChanges[0].PropertyName == nameof(AppEntityWithNavigations.ManyToMany) &&
                                                                     x.EntityChanges[1].PropertyChanges[0].PropertyTypeFullName == typeof(List<AppEntityWithNavigationChildManyToMany>).FullName &&
                                                                     x.EntityChanges[1].PropertyChanges[0].OriginalValue == null &&
                                                                     x.EntityChanges[1].PropertyChanges[0].NewValue == $"[\"{manyToManyId}\"]"));

#pragma warning restore 4014

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.ManyToMany.Clear();

                await repository.UpdateAsync(entity);
                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 2 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithNavigations).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithNavigations.ManyToMany) &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyTypeFullName == typeof(List<AppEntityWithNavigationChildManyToMany>).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges[0].OriginalValue == $"[\"{manyToManyId}\"]" &&
                                                                     x.EntityChanges[0].PropertyChanges[0].NewValue == null &&

                                                                     x.EntityChanges[1].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[1].EntityTypeFullName == typeof(AppEntityWithNavigationChildManyToMany).FullName &&
                                                                     x.EntityChanges[1].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[1].PropertyChanges[0].PropertyName == nameof(AppEntityWithNavigationChildManyToMany.ManyToMany) &&
                                                                     x.EntityChanges[1].PropertyChanges[0].PropertyTypeFullName == typeof(List<AppEntityWithNavigations>).FullName));

#pragma warning restore 4014
    }

    [Fact]
    public async Task Should_Write_AuditLog_For_Json_Property_Changes()
    {
        var entityId = Guid.NewGuid();
        var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithJsonProperty, Guid>>();

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = new AppEntityWithJsonProperty(entityId, "Test Entity")
                {
                    Data = new JsonPropertyObject()
                    {
                        { "Name", "String Name" },
                        { "Value", "String Value"}
                    },
                    Count = 10
                };

                await repository.InsertAsync(entity);

                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Created &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithJsonProperty).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 4 &&

                                                                     x.EntityChanges[0].PropertyChanges[0].OriginalValue == null &&
                                                                     x.EntityChanges[0].PropertyChanges[0].NewValue == "10" &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithJsonProperty.Count) &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyTypeFullName == typeof(int).FullName &&

                                                                     x.EntityChanges[0].PropertyChanges[1].OriginalValue == null &&
                                                                     x.EntityChanges[0].PropertyChanges[1].NewValue == "\"Test Entity\"" &&
                                                                     x.EntityChanges[0].PropertyChanges[1].PropertyName == nameof(AppEntityWithJsonProperty.Name) &&
                                                                     x.EntityChanges[0].PropertyChanges[1].PropertyTypeFullName == typeof(string).FullName &&

                                                                     x.EntityChanges[0].PropertyChanges[2].OriginalValue == null &&
                                                                     x.EntityChanges[0].PropertyChanges[2].NewValue == "\"String Name\"" &&
                                                                     x.EntityChanges[0].PropertyChanges[2].PropertyName == "Data.Name" &&
                                                                     x.EntityChanges[0].PropertyChanges[2].PropertyTypeFullName == typeof(string).FullName &&

                                                                     x.EntityChanges[0].PropertyChanges[3].OriginalValue == null &&
                                                                     x.EntityChanges[0].PropertyChanges[3].NewValue == "\"String Value\"" &&
                                                                     x.EntityChanges[0].PropertyChanges[3].PropertyName == "Data.Value" &&
                                                                     x.EntityChanges[0].PropertyChanges[3].PropertyTypeFullName == typeof(string).FullName));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014


        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.Name = "Updated Test Entity";

                entity.Data["Name"] = "Updated String Name";
                entity.Data["Value"] = "Updated String Value";

                await repository.UpdateAsync(entity);

                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithJsonProperty).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 3 &&

                                                                     x.EntityChanges[0].PropertyChanges[0].OriginalValue == "\"Test Entity\"" &&
                                                                     x.EntityChanges[0].PropertyChanges[0].NewValue == "\"Updated Test Entity\"" &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithJsonProperty.Name) &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyTypeFullName == typeof(string).FullName &&

                                                                     x.EntityChanges[0].PropertyChanges[1].OriginalValue == "\"String Name\"" &&
                                                                     x.EntityChanges[0].PropertyChanges[1].NewValue == "\"Updated String Name\"" &&
                                                                     x.EntityChanges[0].PropertyChanges[1].PropertyName == "Data.Name" &&
                                                                     x.EntityChanges[0].PropertyChanges[1].PropertyTypeFullName == typeof(string).FullName &&

                                                                     x.EntityChanges[0].PropertyChanges[2].OriginalValue == "\"String Value\"" &&
                                                                     x.EntityChanges[0].PropertyChanges[2].NewValue == "\"Updated String Value\"" &&
                                                                     x.EntityChanges[0].PropertyChanges[2].PropertyName == "Data.Value" &&
                                                                     x.EntityChanges[0].PropertyChanges[2].PropertyTypeFullName == typeof(string).FullName));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014
    }

    [Fact]
    public async Task Should_Write_AuditLog_For_Complex_Property_Changes()
    {
        var entityId = Guid.NewGuid();
        var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithComplexProperty, Guid>>();

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = new AppEntityWithComplexProperty(entityId, "Test Entity")
                {
                    ContactInformation = new AppEntityContactInformation
                    {
                        Street = "First Street",
                        Location = new AppEntityContactLocation
                        {
                            City = "First City"
                        }
                    },
                    DisabledContactInformation = new AppEntityContactInformation
                    {
                        Street = "Disabled Street",
                        Location = new AppEntityContactLocation
                        {
                            City = "Disabled City"
                        }
                    }
                };

                await repository.InsertAsync(entity);

                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Created &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithComplexProperty).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 3 &&
                                                                     x.EntityChanges[0].PropertyChanges.Any(pc =>
                                                                         pc.PropertyName == nameof(AppEntityWithComplexProperty.Name) &&
                                                                         pc.OriginalValue == null &&
                                                                         pc.NewValue == "\"Test Entity\"" &&
                                                                         pc.PropertyTypeFullName == typeof(string).FullName) &&
                                                                     x.EntityChanges[0].PropertyChanges.Any(pc =>
                                                                         pc.PropertyName == "ContactInformation.Street" &&
                                                                         pc.OriginalValue == null &&
                                                                         pc.NewValue == "\"First Street\"" &&
                                                                         pc.PropertyTypeFullName == typeof(string).FullName) &&
                                                                     x.EntityChanges[0].PropertyChanges.Any(pc =>
                                                                         pc.PropertyName == "ContactInformation.Location.City" &&
                                                                         pc.OriginalValue == null &&
                                                                         pc.NewValue == "\"First City\"" &&
                                                                         pc.PropertyTypeFullName == typeof(string).FullName) &&
                                                                     x.EntityChanges[0].PropertyChanges.All(pc =>
                                                                         !pc.PropertyName.StartsWith(nameof(AppEntityWithComplexProperty.DisabledContactInformation)))));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.ContactInformation.Location.City = "Updated City";
                entity.DisabledContactInformation.Street = "Updated Disabled Street";

                await repository.UpdateAsync(entity);

                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithComplexProperty).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyName == "ContactInformation.Location.City" &&
                                                                     x.EntityChanges[0].PropertyChanges[0].OriginalValue == "\"First City\"" &&
                                                                     x.EntityChanges[0].PropertyChanges[0].NewValue == "\"Updated City\"" &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyTypeFullName == typeof(string).FullName));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014
    }

    [Fact]
    public async Task Should_Not_Update_Modification_Audit_Properties_When_Only_Disabled_Complex_Property_Changes()
    {
        var entityId = Guid.NewGuid();
        var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithComplexProperty, Guid>>();

        using (var uow = _unitOfWorkManager.Begin())
        {
            var entity = new AppEntityWithComplexProperty(entityId, "Test Entity")
            {
                ContactInformation = new AppEntityContactInformation
                {
                    Street = "First Street",
                    Location = new AppEntityContactLocation
                    {
                        City = "First City"
                    }
                },
                DisabledContactInformation = new AppEntityContactInformation
                {
                    Street = "Disabled Street",
                    Location = new AppEntityContactLocation
                    {
                        City = "Disabled City"
                    }
                }
            };

            await repository.InsertAsync(entity);

            await uow.CompleteAsync();
        }

        using (var uow = _unitOfWorkManager.Begin())
        {
            var entity = await repository.GetAsync(entityId);
            entity.Name = "Updated Test Entity";

            await repository.UpdateAsync(entity);
            await uow.CompleteAsync();
        }

        DateTime? lastModificationTime;
        using (var uow = _unitOfWorkManager.Begin())
        {
            var entity = await repository.GetAsync(entityId);
            lastModificationTime = entity.LastModificationTime;
            lastModificationTime.ShouldNotBeNull();
            await uow.CompleteAsync();
        }

        await Task.Delay(10);

        using (var uow = _unitOfWorkManager.Begin())
        {
            var entity = await repository.GetAsync(entityId);
            entity.DisabledContactInformation.Street = "Updated Disabled Street";

            await repository.UpdateAsync(entity);
            await uow.CompleteAsync();
        }

        using (var uow = _unitOfWorkManager.Begin())
        {
            var entity = await repository.GetAsync(entityId);
            entity.LastModificationTime.ShouldBe(lastModificationTime);
            await uow.CompleteAsync();
        }
    }
}

public class Auditing_DisableLogActionInfo_Tests : Auditing_Tests
{
    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.Configure<AbpAuditingOptions>(options =>
        {
            options.DisableLogActionInfo = true;
        });

        base.AfterAddApplication(services);
    }

    [Fact]
    public async Task Should_DisableLogActionInfo()
    {
        var myAuditedObject1 = GetRequiredService<MyAuditedObject1>();

        await myAuditedObject1.DoItAsync(new InputObject { Value1 = "forty-two", Value2 = 42 });

        await AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.Actions.IsNullOrEmpty()));
    }
}

public class Auditing_SaveEntityHistoryWhenNavigationChanges_Tests : AbpAuditingTestBase
{
    protected IAuditingStore AuditingStore;
    private IAuditingManager _auditingManager;
    private IUnitOfWorkManager _unitOfWorkManager;

    public Auditing_SaveEntityHistoryWhenNavigationChanges_Tests()
    {
        _auditingManager = GetRequiredService<IAuditingManager>();
        _unitOfWorkManager = GetRequiredService<IUnitOfWorkManager>();
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        AuditingStore = Substitute.For<IAuditingStore>();
        services.Replace(ServiceDescriptor.Singleton(AuditingStore));

        services.Configure<AbpAuditingOptions>(options =>
        {
            options.SaveEntityHistoryWhenNavigationChanges = false;
        });
    }

    [Fact]
    public virtual async Task Should_Write_AuditLog_For_ValueObject_Entity()
    {
        var entityId = Guid.NewGuid();
        var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithValueObject, Guid>>();
        await repository.InsertAsync(new AppEntityWithValueObject(entityId, "test name", new AppEntityWithValueObjectAddress("USA")));

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);
                entity.Name = "test name 2";
                entity.AppEntityWithValueObjectAddress = new AppEntityWithValueObjectAddress("England");

                await repository.UpdateAsync(entity);

                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 3 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithValueObject).FullName &&
                                                                     x.EntityChanges[1].ChangeType == EntityChangeType.Created &&
                                                                     x.EntityChanges[1].EntityTypeFullName == typeof(AppEntityWithValueObjectAddress).FullName &&
                                                                     x.EntityChanges[2].ChangeType == EntityChangeType.Deleted &&
                                                                     x.EntityChanges[2].EntityTypeFullName == typeof(AppEntityWithValueObjectAddress).FullName));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.AppEntityWithValueObjectAddress.Country = "Germany";

                await repository.UpdateAsync(entity);
                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithValueObjectAddress).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithValueObjectAddress.Country) &&
                                                                     x.EntityChanges[0].PropertyChanges[0].OriginalValue == "\"England\"" &&
                                                                     x.EntityChanges[0].PropertyChanges[0].NewValue == "\"Germany\""));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.AppEntityWithValueObjectAddress = null;

                await repository.UpdateAsync(entity);
                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Deleted &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithValueObjectAddress).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 2 &&
                                                                     x.EntityChanges[0].PropertyChanges.All(p => p.NewValue == null)));
#pragma warning restore 4014
    }

    [Fact]
    public virtual async Task Should_Not_Write_AuditLog_For_Navigation_Changes()
    {
        var entityId = Guid.NewGuid();
        var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithNavigations, Guid>>();
        await repository.InsertAsync(new AppEntityWithNavigations(entityId, "test name"));

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.FullName = "test full name";

                await repository.UpdateAsync(entity);

                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Updated &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithNavigations).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[0].PropertyChanges[0].OriginalValue == "\"test name\"" &&
                                                                     x.EntityChanges[0].PropertyChanges[0].NewValue == "\"test full name\"" &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithNavigations.FullName) &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyTypeFullName == typeof(string).FullName));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.OneToOne = new AppEntityWithNavigationChildOneToOne
                {
                    ChildName = "ChildName"
                };

                await repository.UpdateAsync(entity);

                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Created &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithNavigationChildOneToOne).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithNavigationChildOneToOne.ChildName) &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyTypeFullName == typeof(string).FullName));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.OneToOne = null;

                await repository.UpdateAsync(entity);

                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Deleted &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithNavigationChildOneToOne).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithNavigationChildOneToOne.ChildName) &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyTypeFullName == typeof(string).FullName));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.OneToMany = new List<AppEntityWithNavigationChildOneToMany>()
                {
                    new AppEntityWithNavigationChildOneToMany
                    {
                        AppEntityWithNavigationId = entity.Id,
                        ChildName = "ChildName1"
                    }
                };

                await repository.UpdateAsync(entity);
                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Created &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithNavigationChildOneToMany).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 2 &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithNavigationChildOneToMany.AppEntityWithNavigationId) &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyTypeFullName == typeof(Guid).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges[1].PropertyName == nameof(AppEntityWithNavigationChildOneToMany.ChildName) &&
                                                                     x.EntityChanges[0].PropertyChanges[1].PropertyTypeFullName == typeof(string).FullName));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.OneToMany.Clear();

                await repository.UpdateAsync(entity);
                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Deleted &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithNavigationChildOneToMany).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 2 &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithNavigationChildOneToMany.AppEntityWithNavigationId) &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyTypeFullName == typeof(Guid).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges[1].PropertyName == nameof(AppEntityWithNavigationChildOneToMany.ChildName) &&
                                                                     x.EntityChanges[0].PropertyChanges[1].PropertyTypeFullName == typeof(string).FullName));
        AuditingStore.ClearReceivedCalls();
#pragma warning restore 4014

        using (var scope = _auditingManager.BeginScope())
        {
            using (var uow = _unitOfWorkManager.Begin())
            {
                var entity = await repository.GetAsync(entityId);

                entity.ManyToMany = new List<AppEntityWithNavigationChildManyToMany>()
                {
                    new AppEntityWithNavigationChildManyToMany
                    {
                        ChildName = "ChildName1"
                    }
                };

                await repository.UpdateAsync(entity);
                await uow.CompleteAsync();
                await scope.SaveAsync();
            }
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Created &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithNavigationChildManyToMany).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithNavigationChildManyToMany.ChildName) &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyTypeFullName == typeof(string).FullName));

#pragma warning restore 4014
    }

    [Fact]
    public virtual async Task Should_Not_Write_AuditLog_For_Navigation_Changes_With_DisableAuditing()
    {
        using (var scope = _auditingManager.BeginScope())
        {
            var repository = ServiceProvider.GetRequiredService<IBasicRepository<AppEntityWithNavigationsAndDisableAuditing, Guid>>();
            var entity = new AppEntityWithNavigationsAndDisableAuditing(Guid.NewGuid(), "test name");
            entity.OneToMany = new List<AppEntityWithNavigationsAndDisableAuditingChildOneToMany>
            {
                new AppEntityWithNavigationsAndDisableAuditingChildOneToMany
                {
                    AppEntityWithNavigationsAndDisableAuditingId = entity.Id,
                    ChildName = "ChildName1"
                }
            };
            await repository.InsertAsync(entity);
            await scope.SaveAsync();
        }

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Any<AuditLogInfo>());
#pragma warning restore 4014

#pragma warning disable 4014
        AuditingStore.Received().SaveAsync(Arg.Is<AuditLogInfo>(x => x.EntityChanges.Count == 1 &&
                                                                     x.EntityChanges[0].ChangeType == EntityChangeType.Created &&
                                                                     x.EntityChanges[0].EntityTypeFullName == typeof(AppEntityWithNavigationsAndDisableAuditing).FullName &&
                                                                     x.EntityChanges[0].PropertyChanges.Count == 1 &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyName == nameof(AppEntityWithNavigationsAndDisableAuditing.Name) &&
                                                                     x.EntityChanges[0].PropertyChanges[0].PropertyTypeFullName == typeof(string).FullName));

#pragma warning restore 4014
    }
}
