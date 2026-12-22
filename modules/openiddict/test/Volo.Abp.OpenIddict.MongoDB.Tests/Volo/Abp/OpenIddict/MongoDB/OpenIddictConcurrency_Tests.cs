using Xunit;

namespace Volo.Abp.OpenIddict.MongoDB;

[Collection(MongoTestCollection.Name)]
public class OpenIddictConcurrency_Tests : OpenIddictConcurrency_Tests<OpenIddictMongoDbTestModule>
{

}
