using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using Volo.Abp.Auditing;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Volo.Abp.TestApp.Domain;
using Volo.Abp.Timing;
using Volo.Abp.Users;
using Xunit;

namespace Volo.Abp.TestApp.Testing;

public abstract class Auditing_Tests<TStartupModule> : TestAppTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    protected Guid? CurrentUserId;

    protected readonly IRepository<Person, Guid> PersonRepository;
    protected readonly IClock Clock;
    protected readonly IDataFilter DataFilter;
    protected readonly IAuditPropertyScopeProvider AuditPropertyScopeProvider;

    protected Auditing_Tests()
    {
        PersonRepository = GetRequiredService<IRepository<Person, Guid>>();
        Clock = GetRequiredService<IClock>();
        DataFilter = GetRequiredService<IDataFilter>();
        AuditPropertyScopeProvider = GetRequiredService<IAuditPropertyScopeProvider>();
    }

    protected override void AfterAddApplication(IServiceCollection services)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(ci => CurrentUserId);

        services.AddSingleton(currentUser);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("4b2790fc-3f51-43d5-88a1-a92d96a9e6ea")]
    public async Task Should_Set_Creation_Properties(string currentUserId)
    {
        if (currentUserId != null)
        {
            CurrentUserId = Guid.Parse(currentUserId);
        }

        var personId = Guid.NewGuid();

        await PersonRepository.InsertAsync(new Person(personId, "Adam", 42));

        var person = await PersonRepository.FindAsync(personId);

        person.ShouldNotBeNull();
        person.CreationTime.ShouldBeLessThanOrEqualTo(Clock.Now);
        person.CreatorId.ShouldBe(CurrentUserId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("4b2790fc-3f51-43d5-88a1-a92d96a9e6ea")]
    public async Task Should_Set_Modification_Properties(string currentUserId)
    {
        if (currentUserId != null)
        {
            CurrentUserId = Guid.Parse(currentUserId);
        }

        var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);
        douglas.LastModificationTime.ShouldBeNull();

        douglas.Age++;

        await PersonRepository.UpdateAsync(douglas);

        douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

        douglas.ShouldNotBeNull();
        douglas.LastModificationTime.ShouldNotBeNull();
        douglas.LastModificationTime.Value.ShouldBeLessThanOrEqualTo(Clock.Now);
        douglas.LastModifierId.ShouldBe(CurrentUserId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("4b2790fc-3f51-43d5-88a1-a92d96a9e6ea")]
    public async Task Should_Set_Deletion_Properties(string currentUserId)
    {
        if (currentUserId != null)
        {
            CurrentUserId = Guid.Parse(currentUserId);
        }

        var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);

        await PersonRepository.DeleteAsync(douglas);

        douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

        douglas.ShouldBeNull();

        using (DataFilter.Disable<ISoftDelete>())
        {
            douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

            douglas.ShouldNotBeNull();
            douglas.DeletionTime.ShouldNotBeNull();
            douglas.DeletionTime.Value.ShouldBeLessThanOrEqualTo(Clock.Now);
            douglas.DeleterId.ShouldBe(CurrentUserId);
        }
    }

    [Fact]
    public async Task Should_Increment_EntityVersion_Property()
    {
        var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);
        douglas.EntityVersion.ShouldBe(0);

        douglas.Age++;

        await PersonRepository.UpdateAsync(douglas);

        douglas = await PersonRepository.FindAsync(TestDataBuilder.UserDouglasId);

        douglas.ShouldNotBeNull();
        douglas.EntityVersion.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Not_Set_Creation_Properties_When_Disabled()
    {
        CurrentUserId = Guid.NewGuid();

        var personId = Guid.NewGuid();
        var creationTime = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        await WithUnitOfWorkAsync(async () =>
        {
            using (AuditPropertyScopeProvider.Disable(AuditPropertyTypes.Creation))
            {
                await PersonRepository.InsertAsync(new Person(personId, "Adam", 42) { CreationTime = creationTime });
            }
        });

        var person = await PersonRepository.GetAsync(personId);

        person.CreationTime.Year.ShouldBe(2020);
        person.CreatorId.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Insert_With_Default_CreationTime_When_Disabled()
    {
        var personId = Guid.NewGuid();

        using (AuditPropertyScopeProvider.Disable(AuditPropertyTypes.CreationTime))
        {
            await PersonRepository.InsertAsync(new Person(personId, "Adam", 42));
        }

        var person = await PersonRepository.GetAsync(personId);

        person.CreationTime.ShouldBe(default);
    }

    [Fact]
    public async Task Should_Not_Set_Modification_Properties_When_Disabled()
    {
        CurrentUserId = Guid.NewGuid();

        await WithUnitOfWorkAsync(async () =>
        {
            var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);

            using (AuditPropertyScopeProvider.Disable())
            {
                douglas.Age++;
                await PersonRepository.UpdateAsync(douglas, autoSave: true);
            }
        });

        var updatedDouglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);

        updatedDouglas.EntityVersion.ShouldBe(1);
        updatedDouglas.LastModificationTime.ShouldBeNull();
        updatedDouglas.LastModifierId.ShouldBeNull();

        updatedDouglas.Age++;
        await PersonRepository.UpdateAsync(updatedDouglas);

        updatedDouglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);

        updatedDouglas.LastModificationTime.ShouldNotBeNull();
        updatedDouglas.LastModifierId.ShouldBe(CurrentUserId);
    }

    [Fact]
    public async Task Should_Not_Set_Deletion_Properties_When_Disabled()
    {
        CurrentUserId = Guid.NewGuid();

        await WithUnitOfWorkAsync(async () =>
        {
            using (AuditPropertyScopeProvider.Disable(AuditPropertyTypes.Deletion))
            {
                await PersonRepository.DeleteAsync(TestDataBuilder.UserDouglasId, autoSave: true);
            }
        });

        using (DataFilter.Disable<ISoftDelete>())
        {
            var douglas = await PersonRepository.GetAsync(TestDataBuilder.UserDouglasId);

            douglas.IsDeleted.ShouldBeTrue();
            douglas.DeletionTime.ShouldBeNull();
            douglas.DeleterId.ShouldBeNull();
        }
    }
}
