using System;
using System.Threading.Tasks;
using Shouldly;
using Xunit;

namespace Volo.Abp.Auditing;

public class AuditPropertyScopeProvider_Tests : AuditPropertySetterTestBase
{
    public AuditPropertyScopeProvider_Tests()
    {
        CurrentUserId = Guid.NewGuid();
    }

    [Fact]
    public void All_Properties_Should_Be_Enabled_By_Default()
    {
        AuditPropertyScopeProvider.IsEnabled(AuditPropertyTypes.All).ShouldBeTrue();
    }

    [Fact]
    public void Should_Not_Set_Any_Audit_Property_When_All_Disabled()
    {
        using (AuditPropertyScopeProvider.Disable())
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

        using (AuditPropertyScopeProvider.Disable(AuditPropertyTypes.Modification))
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
        using (AuditPropertyScopeProvider.Disable(disabled))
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
        using (AuditPropertyScopeProvider.Disable(AuditPropertyTypes.Creation))
        {
            using (AuditPropertyScopeProvider.Disable(AuditPropertyTypes.Modification))
            {
                AuditPropertyScopeProvider.IsEnabled(AuditPropertyTypes.Creation).ShouldBeFalse();
                AuditPropertyScopeProvider.IsEnabled(AuditPropertyTypes.Modification).ShouldBeFalse();
                AuditPropertyScopeProvider.IsEnabled(AuditPropertyTypes.Deletion).ShouldBeTrue();

                using (AuditPropertyScopeProvider.Enable(AuditPropertyTypes.CreationTime))
                {
                    AuditPropertyScopeProvider.IsEnabled(AuditPropertyTypes.CreationTime).ShouldBeTrue();
                    AuditPropertyScopeProvider.IsEnabled(AuditPropertyTypes.CreatorId).ShouldBeFalse();
                    AuditPropertyScopeProvider.IsEnabled(AuditPropertyTypes.Creation).ShouldBeFalse();
                }

                AuditPropertyScopeProvider.IsEnabled(AuditPropertyTypes.CreationTime).ShouldBeFalse();
            }

            AuditPropertyScopeProvider.IsEnabled(AuditPropertyTypes.Creation).ShouldBeFalse();
            AuditPropertyScopeProvider.IsEnabled(AuditPropertyTypes.Modification).ShouldBeTrue();
        }

        AuditPropertyScopeProvider.IsEnabled(AuditPropertyTypes.All).ShouldBeTrue();
    }

    [Fact]
    public async Task Scope_Should_Flow_To_Async_Calls_But_Not_Leak_To_Parallel_Flows()
    {
        var otherFlowChecked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // Runs synchronously until the first await, so the scope is active when it returns.
        var disabledFlow = CheckInDisabledScopeAsync(otherFlowChecked.Task);

        try
        {
            AuditPropertyScopeProvider.IsEnabled(AuditPropertyTypes.All).ShouldBeTrue();
        }
        finally
        {
            otherFlowChecked.SetResult();
        }

        await disabledFlow;
    }

    private async Task CheckInDisabledScopeAsync(Task otherFlowChecked)
    {
        using (AuditPropertyScopeProvider.Disable())
        {
            await otherFlowChecked;
            AuditPropertyScopeProvider.IsEnabled(AuditPropertyTypes.All).ShouldBeFalse();
        }
    }

    private void SetAllProperties()
    {
        AuditPropertySetter.SetCreationProperties(TargetObject);
        AuditPropertySetter.SetModificationProperties(TargetObject);
        AuditPropertySetter.SetDeletionProperties(TargetObject);
    }
}
