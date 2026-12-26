using System;
using System.Threading.Tasks;
using Shouldly;
using Xunit;

namespace Volo.Abp.Auditing;

public class AuditPropertyOptionScope_Tests : AuditPropertySetterTestBase
{
    public AuditPropertyOptionScope_Tests()
    {
        CurrentUserId = Guid.NewGuid();
    }

    [Fact]
    public void All_Properties_Should_Be_Enabled_By_Default()
    {
        AuditPropertyOptionScope.IsEnabled(AuditPropertyTypes.All).ShouldBeTrue();
    }

    [Fact]
    public void Should_Not_Set_Any_Audit_Property_When_All_Disabled()
    {
        using (AuditPropertyOptionScope.Disable())
        {
            SetAllProperties();
        }

        TargetObject.CreationTime.ShouldBe(default);
        TargetObject.CreatorId.ShouldBeNull();
        TargetObject.LastModificationTime.ShouldBeNull();
        TargetObject.LastModifierId.ShouldBeNull();
        TargetObject.DeletionTime.ShouldBeNull();
        TargetObject.DeleterId.ShouldBeNull();
    }

    [Fact]
    public void Should_Keep_Existing_Values_When_Disabled()
    {
        var time = Now.AddYears(-1);
        var userId = Guid.NewGuid();

        TargetObject.LastModificationTime = time;
        TargetObject.LastModifierId = userId;

        using (AuditPropertyOptionScope.Disable(AuditPropertyTypes.Modification))
        {
            AuditPropertySetter.SetModificationProperties(TargetObject);
        }

        TargetObject.LastModificationTime.ShouldBe(time);
        TargetObject.LastModifierId.ShouldBe(userId);
    }

    [Theory]
    [InlineData(AuditPropertyTypes.CreationTime)]
    [InlineData(AuditPropertyTypes.CreatorId)]
    [InlineData(AuditPropertyTypes.LastModificationTime)]
    [InlineData(AuditPropertyTypes.LastModifierId)]
    [InlineData(AuditPropertyTypes.DeletionTime)]
    [InlineData(AuditPropertyTypes.DeleterId)]
    public void Should_Only_Skip_The_Disabled_Property(AuditPropertyTypes disabled)
    {
        using (AuditPropertyOptionScope.Disable(disabled))
        {
            SetAllProperties();
        }

        (TargetObject.CreationTime != default).ShouldBe(disabled != AuditPropertyTypes.CreationTime);
        TargetObject.CreatorId.HasValue.ShouldBe(disabled != AuditPropertyTypes.CreatorId);
        TargetObject.LastModificationTime.HasValue.ShouldBe(disabled != AuditPropertyTypes.LastModificationTime);
        TargetObject.LastModifierId.HasValue.ShouldBe(disabled != AuditPropertyTypes.LastModifierId);
        TargetObject.DeletionTime.HasValue.ShouldBe(disabled != AuditPropertyTypes.DeletionTime);
        TargetObject.DeleterId.HasValue.ShouldBe(disabled != AuditPropertyTypes.DeleterId);
    }

    [Fact]
    public void Nested_Scopes_Should_Combine_And_Restore_The_Previous_State()
    {
        using (AuditPropertyOptionScope.Disable(AuditPropertyTypes.Creation))
        {
            using (AuditPropertyOptionScope.Disable(AuditPropertyTypes.Modification))
            {
                AuditPropertyOptionScope.IsEnabled(AuditPropertyTypes.Creation).ShouldBeFalse();
                AuditPropertyOptionScope.IsEnabled(AuditPropertyTypes.Modification).ShouldBeFalse();
                AuditPropertyOptionScope.IsEnabled(AuditPropertyTypes.Deletion).ShouldBeTrue();

                using (AuditPropertyOptionScope.Enable(AuditPropertyTypes.CreationTime))
                {
                    AuditPropertyOptionScope.IsEnabled(AuditPropertyTypes.CreationTime).ShouldBeTrue();
                    AuditPropertyOptionScope.IsEnabled(AuditPropertyTypes.CreatorId).ShouldBeFalse();
                    AuditPropertyOptionScope.IsEnabled(AuditPropertyTypes.Creation).ShouldBeFalse();
                }

                AuditPropertyOptionScope.IsEnabled(AuditPropertyTypes.CreationTime).ShouldBeFalse();
            }

            AuditPropertyOptionScope.IsEnabled(AuditPropertyTypes.Creation).ShouldBeFalse();
            AuditPropertyOptionScope.IsEnabled(AuditPropertyTypes.Modification).ShouldBeTrue();
        }

        AuditPropertyOptionScope.IsEnabled(AuditPropertyTypes.All).ShouldBeTrue();
    }

    [Fact]
    public async Task Scope_Should_Flow_To_Async_Calls_But_Not_Leak_To_Parallel_Flows()
    {
        var scopeStarted = new TaskCompletionSource<bool>();
        var otherFlowChecked = new TaskCompletionSource<bool>();

        var disabledFlow = Task.Run(async () =>
        {
            using (AuditPropertyOptionScope.Disable())
            {
                scopeStarted.SetResult(true);
                await otherFlowChecked.Task;
                AuditPropertyOptionScope.IsEnabled(AuditPropertyTypes.All).ShouldBeFalse();
            }
        });

        await scopeStarted.Task;
        AuditPropertyOptionScope.IsEnabled(AuditPropertyTypes.All).ShouldBeTrue();
        otherFlowChecked.SetResult(true);

        await disabledFlow;
    }

    private void SetAllProperties()
    {
        AuditPropertySetter.SetCreationProperties(TargetObject);
        AuditPropertySetter.SetModificationProperties(TargetObject);
        AuditPropertySetter.SetDeletionProperties(TargetObject);
    }
}
