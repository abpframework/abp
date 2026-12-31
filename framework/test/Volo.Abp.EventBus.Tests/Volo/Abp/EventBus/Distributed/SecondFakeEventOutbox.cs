using Volo.Abp.DependencyInjection;

namespace Volo.Abp.EventBus.Distributed;

public class SecondFakeEventOutbox : FakeEventOutbox, ISingletonDependency
{
}
