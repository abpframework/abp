# Introducing the Agent Tools Module: Manage What AI Agents Can Do in Your ABP Application

Agent Tools turns the application services of your ABP application into tools that an AI agent can call. A call runs in-process, as the signed-in user and in that user's tenant. The authorization you declared on the service applies, and the call is written to the audit log. The feature ships with ABP 11.1 in two parts: a set of open source packages, and the commercial Agent Tools module that manages the tools per host and tenant. The module requires an ABP Team or a higher license.

## What you get

The open source packages are the runtime. They discover the tools, call them, and serve them to your own chat client or to external agents over the Model Context Protocol (MCP). The commercial packages add management on top.

| | Open source | Commercial |
| --- | --- | --- |
| Expose application services as tools | Yes | Same packages |
| MCP endpoint and OpenIddict configuration | Yes | Same packages |
| Tools for your own `IChatClient` | Yes | Same packages |
| Tool policy (enabled, requires approval) | One policy for the whole application, in `appsettings.json` or code, read at startup | Stored in the database per host and tenant, changed without a restart |
| Management page and HTTP API | No | Yes |
| AI Management integration | No | Yes, with the `Volo.AIManagement.AgentTools` package |
| MCP client presets in the OpenIddict Pro UI | No | Yes, in the MVC UI of the OpenIddict Pro module |

The module does not require AI Management.

## Install the module

You need a solution on **ABP 11.1 or later**. If 11.1 is still a preview when you read this, update the ABP CLI and run `abp switch-to-preview` in the root folder of an existing solution first.

**1. Add the module.** In a layered solution with EF Core, run this in the solution directory:

```bash
abp add-module Volo.AgentTools
```

The command adds the packages and the `DependsOn` entries to each layer, adds `builder.ConfigureAgentTools()` to your `DbContext` and creates a migration. It also **runs the `DbMigrator` on the configured database**, so check its connection string first.

In a **single-layer** solution this command reports no error but adds nothing. Run these in the project folder instead:

```bash
abp add-package Volo.AgentTools.Application
abp add-package Volo.AgentTools.HttpApi
abp add-package Volo.AgentTools.EntityFrameworkCore
abp add-package Volo.AgentTools.Web
```

Then add `builder.ConfigureAgentTools();` to `OnModelCreating` of your `DbContext` (namespace `Volo.AgentTools.EntityFrameworkCore`) and create the migration with `dotnet ef migrations add Added_AgentTools`.

We tested adding the packages and building the solution on a layered MVC solution with EF Core, and through the package route on a single-layer one. For MongoDB and for a manual installation, follow the [installation document](https://abp.io/docs/11.1/modules/agent-tools/installation).

**2. Add the host packages for MCP.** The first step does not install them. In the project folder of the host that runs your application services:

```bash
abp add-package Volo.Abp.AgentTools.Mcp
```

In the project folder of the host that runs your OpenIddict server, and again in the `DbMigrator` if you have one:

```bash
abp add-package Volo.Abp.OpenIddict.AgentTools
```

If your API host validates the tokens of a separate auth server with JwtBearer, also give the MCP endpoint [an authentication scheme of its own](https://abp.io/docs/11.1/framework/infrastructure/artificial-intelligence/agent-tools/mcp#applications-that-validate-tokens-with-jwtbearer). Without a registered scheme the host does not start.

**3. Set the public URL.** In a layered solution, add `App:SelfUrl` to the `appsettings.json` of the `DbMigrator`. The startup templates do not have it there, and without it the `AgentTools` scope is not created.

```json
{
  "App": {
    "SelfUrl": "https://localhost:44300"
  }
}
```

Use the public URL of the host that serves the MCP endpoint. If your auth server is a separate application, its own `App:SelfUrl` is a different URL, so set `AbpAgentToolsOpenIddictOptions.McpResource` to the MCP URL there.

**4. Run the `DbMigrator`.** It creates the `AgentTools` scope and applies any pending migration. In a single-layer solution, run `dotnet run --migrate-database` in the project folder instead.

## Use it

### Choose the services

Nothing is exposed until you include it. Configure this in the module class of the host that runs the application services:

```csharp
Configure<AbpAgentToolOptions>(options =>
{
    options.IncludedServiceTypes.Add(type => type == typeof(IBookAppService));
});
```

Each HTTP API action of an included service becomes one tool, with a name such as `Book_GetList`. Some actions are always skipped, for example anonymous actions and file uploads. Mark a method with `[DisableAgentTool]` to keep it out, and add a `[Description]` to tell the model what it does.

### Connect an agent

The MCP endpoint is served at `/mcp`. An MCP client needs a registration in OpenIddict. In the MVC UI, sign in on the host side, open **Administration** > **OpenId** > **Applications**, choose **New application** and select the preset **MCP client (public, e.g. Claude Code)**. The preset fills in the flows, PKCE, consent and scopes. Enter `claude-code` as the client id and a display name, set the redirect URI to `http://localhost:33418/callback` and save.

If you have a separate auth server, run the `DbMigrator` again after you save the client. It adds the resource permission that Claude Code needs. If you do not use the MVC UI, you can [seed the client from configuration](https://abp.io/docs/11.1/framework/infrastructure/artificial-intelligence/agent-tools/openiddict#client-seed).

Then connect Claude Code, with the URL of your own host:

```bash
claude mcp add --transport http --client-id claude-code --callback-port 33418 my-app https://app.example.com/mcp
```

The user signs in through the browser and accepts the consent page. The agent then sees the tools that this user may use.

![The path of one tool call: the MCP endpoint checks the token and takes the user and tenant from it, then calls the application service in-process; the call is written to the audit log](images/path-of-one-tool-call.png)

### Manage the tools

The module adds the page **Administration** > **Agent tools** to the MVC UI. It lists every tool with two switches, **Enabled** and **Requires approval**. A change is saved at once and applies to the next call. Click a tool name to see the description and the JSON schema that the model gets.

![The Agent tools page for one tenant of a demo application: ten tools with switches for Enabled and Requires approval; five tools are marked as hidden from MCP](images/agent-tools-management-page.png)

*The page as a tenant administrator sees it, with demo data. In this demo, the approval of `Product_Create` was turned off in the configuration.*

The host sets the defaults, and each tenant can override them for itself. Viewing the page requires the `AgentTools.Policy` permission, and changing a value requires `AgentTools.Policy.Manage`. Turn the `AgentTools.Enable` feature off to switch the tools off for a tenant or an edition.

The React Admin Console of layered and single-layer solutions has the page too, when the module is installed in the host. There is no Blazor or Angular page, but you can use the HTTP API from any client.

### Use the tools in AI Management chat

Add the `Volo.AIManagement.AgentTools` package to the host that runs the chat, and list the workspaces that should get the tools in `AIManagementAgentToolsOptions.EnabledWorkspaces`. No workspace gets them by default. The chat and the application services must run in the same process.

## Good to know before you enable it

- **Writes require approval by default.** Only `GET` actions run without it. The HTTP verb decides this, so a `GET` method that changes data counts as a read.
- **MCP and AI Management chat have no approval step.** They do not offer a tool that requires approval, so both are read-only by default. If you turn the approval off for a write tool, it runs without asking anyone. Your own chat client can implement approvals.
- **The checks are the ones you declared.** A service method without `[Authorize]` or another permission check can be called by any signed-in user who can connect an agent. Global authorization filters and endpoint policies are not applied to tool calls.
- **Results are not filtered.** The policy works per tool, not per field. The agent gets what the method returns, so review the DTOs of the services you include.
- **Tenants can override the host.** A tenant administrator with the manage permission can enable a tool that the host disabled, or turn its approval off. To keep a tool away from everyone, exclude it in code.
- **Several instances need a shared cache.** Without a shared distributed cache, such as Redis, other instances can use the old policy for up to 10 minutes.

Go through the [production checklist](https://abp.io/docs/11.1/framework/infrastructure/artificial-intelligence/agent-tools/security#production-checklist) before you go live.

## Documentation

- [Agent Tools module](https://abp.io/docs/11.1/modules/agent-tools): [installation](https://abp.io/docs/11.1/modules/agent-tools/installation), [policy and management page](https://abp.io/docs/11.1/modules/agent-tools/policy), [AI Management integration](https://abp.io/docs/11.1/modules/agent-tools/ai-management), [MCP client preset](https://abp.io/docs/11.1/modules/agent-tools/openiddict-preset)
- [Open source Agent Tools packages](https://abp.io/docs/11.1/framework/infrastructure/artificial-intelligence/agent-tools)
- Further reading, on how we use the open source packages ourselves: [An AI Agent Is Only as Safe as the Application Under It](https://abp.io/community/articles/abp-agent-tools-secure-ai-agents-for-dotnet-3f9u6vmm)
