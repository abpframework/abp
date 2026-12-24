using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Shouldly;
using Xunit;

namespace Volo.Abp.Identity.AspNetCore;

public class HttpContextIdentitySessionValidationResultAccessor_Tests
{
    private readonly HttpContextAccessor _httpContextAccessor = new() { HttpContext = new DefaultHttpContext() };
    private readonly HttpContextIdentitySessionValidationResultAccessor _accessor;

    public HttpContextIdentitySessionValidationResultAccessor_Tests()
    {
        _accessor = new HttpContextIdentitySessionValidationResultAccessor(_httpContextAccessor);
    }

    [Fact]
    public void Should_Keep_The_Result_During_The_Request()
    {
        _accessor.GetOrNull("session").ShouldBeNull();

        _accessor.Set("session", true);

        _accessor.GetOrNull("session").ShouldBe(true);
        _accessor.GetOrNull("other-session").ShouldBeNull();
    }

    [Fact]
    public void Should_Not_Keep_The_Result_During_A_Hub_Connection()
    {
        // The session may have been validated before the endpoint is selected.
        _accessor.Set("session", true);

        _httpContextAccessor.HttpContext!.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new HubMetadata(typeof(Hub))), "hub"));
        _accessor.GetOrNull("session").ShouldBeNull();

        _accessor.Set("session", true);
        _accessor.GetOrNull("session").ShouldBeNull();
    }
}
