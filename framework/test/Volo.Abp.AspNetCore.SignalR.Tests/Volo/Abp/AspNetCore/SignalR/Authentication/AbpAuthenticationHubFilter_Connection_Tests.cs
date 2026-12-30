using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Encodings.Web;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shouldly;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Claims;
using Volo.Abp.Users;
using Xunit;

namespace Volo.Abp.AspNetCore.SignalR.Authentication;

[Collection("AbpAspNetCoreSignalR")]
public class AbpAuthenticationHubFilter_Connection_Tests : AbpAspNetCoreTestBase<Program>
{
    private const string UserHeaderName = "X-Test-User";

    private static readonly string[] AdminRole = { "admin" };
    private static readonly string[] GuestRole = { "guest" };

    private readonly TestUsers _users = new();
    private readonly TestHubLog _log = new();

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(_users);
        services.AddSingleton(_log);
        services.AddSingleton<TestService>();
        services.AddTransient<TestDynamicClaimsPrincipalContributor>();
        services.AddSingleton<IAuthorizationHandler, ClientArgumentsAuthorizationHandler>();
        services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>("Test", null);
        services.Configure<AuthorizationOptions>(options =>
        {
            options.AddPolicy("ClientArguments", policy => policy.AddRequirements(new ClientArgumentsRequirement()));
        });
        services.Configure<AbpClaimsPrincipalFactoryOptions>(options =>
        {
            options.IsDynamicClaimsEnabled = true;
            options.DynamicContributors.Clear();
            options.DynamicContributors.Add<TestDynamicClaimsPrincipalContributor>();
        });
        services.Configure<AbpSignalROptions>(options =>
        {
            // Refresh the dynamic claims for every invocation.
            options.CheckDynamicClaimsInterval = null;
        });
        services.Configure<AbpEndpointRouterOptions>(options =>
        {
            options.EndpointConfigureActions.Add(context =>
            {
                context.Endpoints.MapHub<PlainTestHub>("/test/plain");
                context.Endpoints.MapHub<TypedTestHub>("/test/typed");
                context.Endpoints.MapHub<DynamicTestHub>("/test/dynamic");
                context.Endpoints.MapHub<AbpTestHub>("/test/abp");
                context.Endpoints.MapHub<AbpTypedTestHub>("/test/abp-typed");
                context.Endpoints.MapHub<AdminTestHub>("/test/admin");
                context.Endpoints.MapHub<PlainTestHub>("/test/admin-endpoint").RequireAuthorization(policy => policy.RequireRole("admin"));
                context.Endpoints.MapHub<MethodsTestHub>("/test/methods");
            });
        });
    }

    public static IEnumerable<object[]> HubsAndTransports =>
        from hub in new[] { "plain", "typed", "dynamic", "abp", "abp-typed", "admin", "admin-endpoint" }
        from transport in new[] { HttpTransportType.WebSockets, HttpTransportType.ServerSentEvents, HttpTransportType.LongPolling }
        select new object[] { hub, transport };

    [Theory]
    [MemberData(nameof(HubsAndTransports))]
    public async Task Should_Use_The_Dynamic_Claims_In_All_Hubs(string hub, HttpTransportType transport)
    {
        var isAdminHub = hub.StartsWith("admin");
        await using var connection = await ConnectAsync(hub, "john", transport);

        (await connection.InvokeAsync<string[]>("GetRoles")).ShouldBe(AdminRole);
        (await connection.InvokeAsync<string>("AdminMethod")).ShouldBe("john");

        _users.Roles["john"] = GuestRole;

        await ShouldBeUnauthorizedAsync(connection, "AdminMethod");
        if (isAdminHub)
        {
            await ShouldBeUnauthorizedAsync(connection, "GetRoles");
        }
        else
        {
            (await connection.InvokeAsync<string[]>("GetRoles")).ShouldBe(GuestRole);
        }

        _users.Roles["john"] = AdminRole;

        (await connection.InvokeAsync<string[]>("GetRoles")).ShouldBe(AdminRole);
        (await connection.InvokeAsync<string>("AdminMethod")).ShouldBe("john");
        _log.Entries.Count(x => x == "AdminMethod:john").ShouldBe(2);
    }

    [Theory]
    [MemberData(nameof(HubsAndTransports))]
    public async Task Should_Close_Only_The_Connections_Of_The_User_That_Is_No_Longer_Authenticated(string hub, HttpTransportType transport)
    {
        await using var connection = await ConnectAsync(hub, "john", transport);
        await using var otherConnection = await ConnectAsync(hub, "jane", transport);
        var closed = new TaskCompletionSource();
        connection.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };

        _users.Roles["john"] = null;

        await Should.ThrowAsync<Exception>(() => connection.InvokeAsync<string>("AdminMethod"));
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        _log.Entries.ShouldNotContain("AdminMethod:john");

        (await otherConnection.InvokeAsync<string>("AdminMethod")).ShouldBe("jane");
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("admin-endpoint")]
    public async Task Should_Not_Connect_When_The_Role_Is_Already_Removed(string hub)
    {
        _users.Roles["john"] = GuestRole;

        await using var connection = CreateConnection(hub, "john");
        var closed = new TaskCompletionSource();
        connection.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };

        // The server closes the connection after the handshake.
        await connection.StartAsync();
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        _log.Entries.ShouldNotContain("Connected:guest");
    }

    [Fact]
    public async Task Should_Use_The_Dynamic_Claims_When_The_Connection_Starts_And_Ends()
    {
        _users.Roles["john"] = GuestRole;

        await using (var connection = await ConnectAsync("abp", "john"))
        {
            await connection.InvokeAsync<string[]>("GetRoles");
        }

        await _log.WaitForAsync("Disconnected:john");
        _log.Entries.ShouldContain("Connected:guest");
    }

    [Fact]
    public async Task Should_Not_Refresh_The_Anonymous_User()
    {
        await using var connection = await ConnectAsync("abp", null);

        (await connection.InvokeAsync<string[]>("GetRoles")).ShouldBeEmpty();
        await ShouldBeUnauthorizedAsync(connection, "AdminMethod");
        _users.RefreshCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Should_Invoke_All_Kinds_Of_Hub_Methods(bool isDynamicClaimsEnabled)
    {
        GetRequiredService<IOptions<AbpClaimsPrincipalFactoryOptions>>().Value.IsDynamicClaimsEnabled = isDynamicClaimsEnabled;

        await using var connection = CreateConnection("methods", "john");
        connection.On("Ask", () => "answer");
        await connection.StartAsync();

        await connection.InvokeAsync("Void", "text");
        await connection.InvokeAsync("Task", "text");
        await connection.SendAsync("Send", "text");
        await _log.WaitForAsync("Send:john");
        _log.Entries.ShouldContain("Void:john");
        _log.Entries.ShouldContain("Task:john");

        (await connection.InvokeAsync<string>("ValueTask", "text")).ShouldBe("john");
        (await connection.InvokeAsync<string>("Inherited", "text")).ShouldBe("john");
        (await connection.InvokeAsync<string>("renamed", "text")).ShouldBe("john");
        (await connection.InvokeAsync<string>("Services", "text")).ShouldBe("john");
        (await connection.InvokeAsync<string>("ClientResult", "text")).ShouldBe("answer");
        (await connection.InvokeAsync<int>("UploadStream", "text", GetNumbersAsync())).ShouldBe(6);
        (await connection.InvokeAsync<int>("UploadChannel", "text", GetNumbersAsync())).ShouldBe(6);
        (await connection.StreamAsync<int>("Stream", "text").ToListAsync()).ShouldBe(new[] { 1, 2, 3 });
        (await connection.StreamAsync<int>("Channel", "text").ToListAsync()).ShouldBe(new[] { 1, 2, 3 });
        (await connection.StreamAsync<string>("StreamWithUser", "text").ToListAsync()).ShouldBe(new[] { "john" });

        (await Should.ThrowAsync<HubException>(() => connection.InvokeAsync("Error", "text"))).Message.ShouldContain("test error");
        await ShouldBeUnauthorizedAsync(connection, "ValueTask", "wrong text");
        (await connection.InvokeAsync<string>("ValueTask", "text")).ShouldBe("john");

        (_users.RefreshCount > 0).ShouldBe(isDynamicClaimsEnabled);
    }

    [Fact]
    public async Task Should_Not_Mix_The_Users_Of_Parallel_Invocations()
    {
        var userNames = Enumerable.Range(0, 10).Select(x => "user" + x).ToArray();
        var connections = await Task.WhenAll(userNames.Select(x => ConnectAsync("methods", x)));

        try
        {
            await Task.WhenAll(connections.Select(async (connection, index) =>
            {
                for (var i = 0; i < 10; i++)
                {
                    var streams = Enumerable.Range(0, 5).Select(_ => connection.StreamAsync<string>("StreamWithUser", "text").ToListAsync().AsTask());
                    (await Task.WhenAll(streams)).SelectMany(x => x).ShouldAllBe(x => x == userNames[index]);
                    (await connection.InvokeAsync<string>("ValueTask", "text")).ShouldBe(userNames[index]);
                }
            }));
        }
        finally
        {
            await Task.WhenAll(connections.Select(x => x.DisposeAsync().AsTask()));
        }
    }

    private static async Task ShouldBeUnauthorizedAsync(HubConnection connection, string methodName, params object[] arguments)
    {
        (await Should.ThrowAsync<HubException>(() => connection.InvokeCoreAsync<object>(methodName, arguments)))
            .Message.ShouldContain($"Failed to invoke '{methodName}' because user is unauthorized");
        connection.State.ShouldBe(HubConnectionState.Connected);
    }

    private static async IAsyncEnumerable<int> GetNumbersAsync()
    {
        for (var i = 1; i <= 3; i++)
        {
            await Task.Yield();
            yield return i;
        }
    }

    private async Task<HubConnection> ConnectAsync(string hub, string userName, HttpTransportType transport = HttpTransportType.WebSockets)
    {
        var connection = CreateConnection(hub, userName, transport);
        await connection.StartAsync();
        return connection;
    }

    private HubConnection CreateConnection(string hub, string userName, HttpTransportType transport = HttpTransportType.WebSockets)
    {
        return new HubConnectionBuilder()
            .WithUrl(new Uri(Server.BaseAddress, "/test/" + hub), options =>
            {
                options.Transports = transport;
                options.HttpMessageHandlerFactory = _ => Server.CreateHandler();
                options.WebSocketFactory = async (context, cancellationToken) =>
                {
                    var client = Server.CreateWebSocketClient();
                    client.ConfigureRequest = request => request.Headers[UserHeaderName] = userName;
                    return await client.ConnectAsync(context.Uri, cancellationToken);
                };

                if (userName != null)
                {
                    options.Headers[UserHeaderName] = userName;
                }
            })
            .Build();
    }

    private class TestUsers
    {
        private int _refreshCount;

        // A user without an entry is an admin, a user with a null entry no longer exists.
        public ConcurrentDictionary<string, string[]> Roles { get; } = new();

        public int RefreshCount => _refreshCount;

        public void Refreshed() => Interlocked.Increment(ref _refreshCount);
    }

    public class TestHubLog
    {
        private readonly ConcurrentQueue<string> _entries = new();

        public IReadOnlyList<string> Entries => _entries.ToArray();

        public void Add(string entry) => _entries.Enqueue(entry);

        public async Task WaitForAsync(string entry)
        {
            using var cancellationTokenSource = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (!_entries.Contains(entry))
            {
                await Task.Delay(10, cancellationTokenSource.Token);
            }
        }
    }

    public class TestService
    {
    }

    private class TestAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public TestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var userName = Request.Headers[UserHeaderName].ToString();
            if (userName.IsNullOrEmpty())
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity(new[]
            {
                new Claim(AbpClaimTypes.UserId, new Guid(MD5.HashData(Encoding.UTF8.GetBytes(userName))).ToString()),
                new Claim(AbpClaimTypes.UserName, userName),
                new Claim(AbpClaimTypes.Role, "admin")
            }, Scheme.Name, AbpClaimTypes.UserName, AbpClaimTypes.Role);
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    [DisableConventionalRegistration]
    private class TestDynamicClaimsPrincipalContributor : IAbpDynamicClaimsPrincipalContributor
    {
        private readonly TestUsers _users;

        public TestDynamicClaimsPrincipalContributor(TestUsers users)
        {
            _users = users;
        }

        public async Task ContributeAsync(AbpClaimsPrincipalContributorContext context)
        {
            _users.Refreshed();
            await Task.Yield();

            var identity = context.ClaimsPrincipal.Identities.First();
            var roles = _users.Roles.GetValueOrDefault(identity.Name!, AdminRole);
            if (roles == null)
            {
                context.ClaimsPrincipal = new ClaimsPrincipal(new ClaimsIdentity());
                return;
            }

            identity.RemoveAll(AbpClaimTypes.Role);
            identity.AddClaims(roles.Select(x => new Claim(AbpClaimTypes.Role, x)));
        }
    }

    private class ClientArgumentsRequirement : IAuthorizationRequirement
    {
    }

    private class ClientArgumentsAuthorizationHandler : AuthorizationHandler<ClientArgumentsRequirement, HubInvocationContext>
    {
        protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, ClientArgumentsRequirement requirement, HubInvocationContext resource)
        {
            if (resource.HubMethodArguments.Count == 1 && resource.HubMethodArguments[0] is "text")
            {
                context.Succeed(requirement);
            }

            return Task.CompletedTask;
        }
    }

    public interface ITestClient
    {
        Task<string> Ask();
    }

    [DisableAutoHubMap]
    public class PlainTestHub : Hub
    {
        private readonly ICurrentUser _currentUser;
        private readonly TestHubLog _log;

        public PlainTestHub(ICurrentUser currentUser, TestHubLog log)
        {
            _currentUser = currentUser;
            _log = log;
        }

        public string[] GetRoles() => _currentUser.Roles;

        [Authorize(Roles = "admin")]
        public string AdminMethod()
        {
            _log.Add("AdminMethod:" + _currentUser.UserName);
            return _currentUser.UserName;
        }

        public override Task OnConnectedAsync()
        {
            _log.Add("Connected:" + _currentUser.Roles.FirstOrDefault());
            return base.OnConnectedAsync();
        }
    }

    [Authorize(Roles = "admin")]
    [DisableAutoHubMap]
    public class AdminTestHub : PlainTestHub
    {
        public AdminTestHub(ICurrentUser currentUser, TestHubLog log)
            : base(currentUser, log)
        {
        }
    }

    [DisableAutoHubMap]
    public class TypedTestHub : Hub<ITestClient>
    {
        private readonly ICurrentUser _currentUser;
        private readonly TestHubLog _log;

        public TypedTestHub(ICurrentUser currentUser, TestHubLog log)
        {
            _currentUser = currentUser;
            _log = log;
        }

        public string[] GetRoles() => _currentUser.Roles;

        [Authorize(Roles = "admin")]
        public string AdminMethod()
        {
            _log.Add("AdminMethod:" + _currentUser.UserName);
            return _currentUser.UserName;
        }
    }

    [DisableAutoHubMap]
    public class DynamicTestHub : DynamicHub
    {
        private readonly ICurrentUser _currentUser;
        private readonly TestHubLog _log;

        public DynamicTestHub(ICurrentUser currentUser, TestHubLog log)
        {
            _currentUser = currentUser;
            _log = log;
        }

        public string[] GetRoles() => _currentUser.Roles;

        [Authorize(Roles = "admin")]
        public string AdminMethod()
        {
            _log.Add("AdminMethod:" + _currentUser.UserName);
            return _currentUser.UserName;
        }
    }

    [DisableAutoHubMap]
    public class AbpTestHub : AbpHub
    {
        private readonly TestHubLog _log;

        public AbpTestHub(TestHubLog log)
        {
            _log = log;
        }

        public string[] GetRoles() => CurrentUser.Roles;

        [Authorize(Roles = "admin")]
        public string AdminMethod()
        {
            _log.Add("AdminMethod:" + CurrentUser.UserName);
            return CurrentUser.UserName;
        }

        public override Task OnConnectedAsync()
        {
            _log.Add("Connected:" + CurrentUser.Roles.FirstOrDefault());
            return base.OnConnectedAsync();
        }

        public override Task OnDisconnectedAsync(Exception exception)
        {
            _log.Add("Disconnected:" + CurrentUser.UserName);
            return base.OnDisconnectedAsync(exception);
        }
    }

    [DisableAutoHubMap]
    public class AbpTypedTestHub : AbpHub<ITestClient>
    {
        private readonly TestHubLog _log;

        public AbpTypedTestHub(TestHubLog log)
        {
            _log = log;
        }

        public string[] GetRoles() => CurrentUser.Roles;

        [Authorize(Roles = "admin")]
        public string AdminMethod()
        {
            _log.Add("AdminMethod:" + CurrentUser.UserName);
            return CurrentUser.UserName;
        }
    }

    public abstract class MethodsTestHubBase : AbpHub<ITestClient>
    {
        [Authorize("ClientArguments")]
        public string Inherited(string text) => CurrentUser.UserName;
    }

    [Authorize]
    [DisableAutoHubMap]
    public class MethodsTestHub : MethodsTestHubBase
    {
        private readonly TestHubLog _log;

        public MethodsTestHub(TestHubLog log)
        {
            _log = log;
        }

        [Authorize("ClientArguments")]
        public void Void(string text) => _log.Add("Void:" + CurrentUser.UserName);

        [Authorize("ClientArguments")]
        public async Task Task(string text)
        {
            await System.Threading.Tasks.Task.Yield();
            _log.Add("Task:" + CurrentUser.UserName);
        }

        [Authorize("ClientArguments")]
        public void Send(string text) => _log.Add("Send:" + CurrentUser.UserName);

        [Authorize("ClientArguments")]
        public async ValueTask<string> ValueTask(string text)
        {
            await System.Threading.Tasks.Task.Yield();
            return CurrentUser.UserName;
        }

        [HubMethodName("renamed")]
        [Authorize("ClientArguments")]
        public string Original(string text) => CurrentUser.UserName;

        [Authorize("ClientArguments")]
        public string Services([FromServices] TestService service, string text)
        {
            service.ShouldNotBeNull();
            return CurrentUser.UserName;
        }

        [Authorize("ClientArguments")]
        public Task<string> ClientResult(string text) => Clients.Client(Context.ConnectionId).Ask();

        [Authorize("ClientArguments")]
        public async Task<int> UploadStream(string text, IAsyncEnumerable<int> numbers) => await numbers.SumAsync();

        [Authorize("ClientArguments")]
        public async Task<int> UploadChannel(string text, ChannelReader<int> numbers) => await numbers.ReadAllAsync().SumAsync();

        [Authorize("ClientArguments")]
        public IAsyncEnumerable<int> Stream(string text, CancellationToken cancellationToken) => GetNumbersAsync();

        [Authorize("ClientArguments")]
        public ChannelReader<int> Channel(string text, CancellationToken cancellationToken)
        {
            var channel = System.Threading.Channels.Channel.CreateUnbounded<int>();
            for (var i = 1; i <= 3; i++)
            {
                channel.Writer.TryWrite(i);
            }

            channel.Writer.Complete();
            return channel.Reader;
        }

        [Authorize("ClientArguments")]
        public IAsyncEnumerable<string> StreamWithUser(string text)
        {
            return new[] { CurrentUser.UserName }.ToAsyncEnumerable();
        }

        [Authorize("ClientArguments")]
        public void Error(string text) => throw new HubException("test error");
    }
}
