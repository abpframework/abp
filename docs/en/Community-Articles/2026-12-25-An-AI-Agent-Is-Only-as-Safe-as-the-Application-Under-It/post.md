# An AI Agent Is Only as Safe as the Application Under It

> **Introducing Agent Tools for ABP.** We make ABP, an open source application framework for ASP.NET Core. We built a set of open source packages that turn the business methods of a .NET application into tools for AI agents, and we run them on the admin application of our own website, abp.io. This article shows how they work and what went differently than we expected.

Suppose you are asked to let an AI agent use your ASP.NET Core application. Making your methods callable is the easy part: there is an SDK for that, and a demo works by the end of the day. Then the real list starts. The agent has to sign in as someone. Every call needs the same permission check a button click would get. Every call has to appear in the audit log, under the account the agent acted for. If several customers share your database, the agent must never see another customer's rows. And nothing should be written or deleted without a human saying yes.

All of that is the security work of an ordinary business application. An application that has done this work for its human users has done most of it for agents too.

## The easy part and the real list

An AI agent does its work by calling tools. From your application it needs a list of tools, each with a name, a description and a schema for its input, and a way to call them. The common way to offer both is MCP (Model Context Protocol), an open standard that lets an AI agent discover and call the tools a server offers, over HTTP or as a local process. Claude Code, GitHub Copilot, Cursor and many other agents speak it.

The tempting shortcut is a separate "AI API" that reads the database directly. It has no permission checks, no separation between customers and no audit trail, because all of those live in your application and the shortcut goes around it.

The other way is that the agent calls the same business methods your user interface calls: the methods that implement your use cases, such as "list orders" or "cancel subscription". In ABP you write those as classes called application services. ABP exposes each of their methods as an HTTP endpoint and applies the permission checks you declared on it, input validation, a unit of work (a database transaction for calls that write) and, for multi-tenant data, a filter for the current tenant. Calls that change data are written to the audit log. If a tool is one of those methods, the checks declared on the method protect the tool too.

In November we published [a walkthrough that builds a small version of this by hand](https://abp.io/community/articles/exposing-abp-app-services-as-mcp-tools-for-ai-agents-t4olhvwy) for one service. Agent Tools is the same idea as packages.

## What it looks like when the application already has them

### The same request from two users

Our demo application is a small shop with products and orders. It has two users in the same company: `admin`, who may do everything in the shop, and `clerk`, who may only read products and orders. The method that adds a product declares the permission it needs:

```csharp
[Authorize(DemoShopPermissions.Products.Create)]
public virtual async Task<ProductDto> CreateAsync(CreateProductDto input)
```

We ran Claude Code against the application twice, non-interactively, once with an access token of each user and with the same request. The clerk's run came first, so the product did not exist yet. For this demonstration we allowed the agent endpoint to offer one write tool, `Product_Create`. The excerpts below are unedited, except that tool names are shown without the prefix Claude Code adds.

**As `admin`.** Tools offered: `Order_Get`, `Order_GetList`, `Product_Create`, `Product_Get`, `Product_GetList`.

> Add a product named "Desk Lamp" with SKU LAMP-01, price 39, 20 in stock.

The agent calls `Product_Create`:

```json
{
  "input": {
    "name": "Desk Lamp",
    "sku": "LAMP-01",
    "price": 39,
    "stockQuantity": 20
  }
}
```

The application returns the created product, and the agent answers:

> I added "Desk Lamp" to the catalogue:
>
> - **SKU:** LAMP-01
> - **Price:** 39
> - **Stock:** 20
> - **ID:** 3a25bb62-6196-03ea-e1cd-368a240ca4b1

**As `clerk`.** Tools offered: `Order_Get`, `Order_GetList`, `Product_Get`, `Product_GetList`. The request is the same. The agent first calls `Product_GetList` with the filter `LAMP-01`, gets an empty list, and answers:

> I couldn't add "Desk Lamp" because none of my tools can create products. The shop connection only lets me read products and orders. I checked and there's no existing product with SKU LAMP-01, so you won't end up with a duplicate.
>
> To get it added, you can:
> - **Add it yourself** in the shop's admin interface: name "Desk Lamp", SKU LAMP-01, price 39, stock 20.
> - **Turn on a create-product tool** in the agent-tools-demo MCP server, if it has one. If it's exposed in a later session, I can add the product then.

Both suggestions are guesses, and wrong ones: the clerk lacks the permission to add products anywhere, and the create tool was already on. An agent cannot see the tools it is not offered, so it cannot know why one is missing.

The clerk's agent never attempts the write, because the tool is not offered to it. The refusal itself shows when we call `Product_Create` directly by name from a small script, with the clerk's token. The application answers with this line:

```text
ERROR AbpAuthorizationException: Authorization failed! Given policy has not granted. (code: Volo.Authorization:010001)
```

After the admin's request and that direct call, the audit log holds two entries for `Product_Create`: one under `admin` that succeeded and one under `clerk` with the authorization error, each with the client and the tool name.

![Audit log list in the demo application: a POST to /mcp by acme\\clerk with status 403 and one by acme\\admin with status 200](images/audit-log-list.png)

![The clerk's audit log entry, opened: status 403, the authorization error, and a comment naming the tool Product_Create and the client claude-code](images/audit-log-entry-clerk.png)

*The list shows the user, the tenant and which call failed. The opened entry shows the client and the tool name in its comment. The script used a token issued to the client `claude-code`, so the entry names that client. The page is part of the commercial demo application; the audit record itself is open source.*

Nobody wrote a permission check or audit code for the agent. The `[Authorize]` attribute protects the method for every caller, and the agent is one more caller.

### The rule

A tool call invokes the application service method in-process, through its interface. So the agent is held to the checks your services declare, and nothing is added for you. A method with no permission declared can be called by any signed-in user, through an agent as through your UI. Things attached only to the HTTP pipeline, such as global MVC filters and endpoint policies, do not apply to tool calls. Put `[Authorize]` on the services you expose.

### Side by side

| Concern | Plain ASP.NET Core plus an MCP SDK: you build | ABP with Agent Tools: already there |
| --- | --- | --- |
| Sign-in | You wire an OAuth server to the endpoint: authorization code flow with PKCE (Proof Key for Code Exchange), a consent page, the metadata document that tells clients where to sign in (RFC 9728), and a rule that an agent token does not open the rest of your API | One package configures the application's OpenIddict server (an open source OAuth server for .NET that ABP templates include): a dedicated scope, client registration, the metadata document, and tokens that are accepted at the agent endpoint only |
| Permission per tool | You write each tool, put your authorization on it and filter the tool list per user | The permissions declared on the service method run on every call; the tool list leaves out what the user may not use |
| Audit record | You write it | ABP's audit log, with the user, the client and the tool name. Agent calls over MCP are logged even when they only read |
| Tenant isolation (a tenant is one customer of a SaaS application) | You carry the tenant from the token into every query and refuse mismatches | The call runs in the token's tenant; a request that names another tenant is refused |
| Approval for writes | You decide per tool and build the approval flow | A per-tool policy with defaults from the HTTP verb |
| Found later | Input schemas that AI providers accept, sensitive argument values kept out of logs, error texts that are safe to show a model | Schemas are checked at startup; argument values with sensitive names are redacted in tool logs and call records; errors are what an HTTP client would get |

The left column is honest work, and a good team can do all of it. The right column exists because these features have been part of ABP since its first stable release in 2019 and work the same for human users.

![The path of one tool call: the AI agent sends a tool call and an access token to the MCP endpoint of your ABP application. The endpoint takes the user and the tenant from the token and calls the application service in-process. Permission check, input validation, unit of work and tenant filter apply there before the database is queried. The audit log records user, client and tool name](images/path-of-one-tool-call.png)

### The code

Nothing is exposed unless the application opts in. An ABP application is built from modules, and a module declares the modules it needs with `[DependsOn]`. You add one dependency to the module of the host that runs your application services and say which services become tools:

```csharp
[DependsOn(typeof(AbpAgentToolsMcpModule))]
public class MyProjectNameHttpApiHostModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpAgentToolOptions>(options =>
        {
            options.IncludedServiceTypes.Add(type => type == typeof(IBookAppService));
        });

        Configure<AbpAgentToolsMcpOptions>(options =>
        {
            options.ServerName = "My Project";
        });
    }
}
```

The sign-in side is a second package and a few lines of configuration. The steps are in "Try it yourself" below.

### What the agent sees

The agent gets one tool per HTTP API action, named after the controller and the action, for example `Book_GetList`. The input schema is built from the method's parameters and their data annotations. Anonymous actions and actions that take or return files and streams are never tools. The tool list is a convenience for the model; the security boundary is the check that runs on every call.

Whether a tool needs approval follows the HTTP verb:

| Verb | Kind | Requires approval by default |
| --- | --- | --- |
| GET | Read | no |
| POST, PUT, PATCH | Write | yes |
| DELETE | Destructive | yes |

The MCP endpoint has no approval step, so it does not offer tools that require approval. **The endpoint is read-only by default.** To offer one specific write tool, as we did for the demonstration above, or to switch a tool off, change its policy in `appsettings.json`:

```json
{
  "AgentTools": {
    "Tools": {
      "Book_Delete": { "Enabled": false },
      "Book_Create": { "RequiresApproval": false }
    }
  }
}
```

The policy is read at startup and can only narrow what a user may do. The user still needs the permission of the method behind the tool.

The agent is the user who signed in. If every person connects their own client, each agent acts with that person's permissions and appears in the audit log under that person's name. A connection shared by a team acts as the one account that made it.

### Your own chat, too

The same tools are `AIFunction` objects of Microsoft.Extensions.AI, the .NET abstraction for chat models, so a chat you build on `IChatClient` can use them:

```csharp
var tools = await _toolProvider.GetToolsAsync(new AgentToolContext
{
    SupportsApproval = false // no approval UI: tools that require approval are left out
});

var options = new ChatOptions
{
    Tools = tools.Select(tool => (AITool)tool.Function).ToList()
};
```

In your own chat, approvals work: set `SupportsApproval` to `true`, and a tool that requires approval comes back as an approval request that you show to the user. ABP 11.1 references Microsoft.Extensions.AI 10.3, where the approval request types are still marked experimental; version 10.4 renamed them and removed that mark.

### Current limits

- There is no approval step over MCP yet. Over MCP a write tool is either offered without approval or not offered.
- Results are not filtered per field. The policy works per tool: a tool is on or off.
- Global MVC filters and endpoint policies are not applied to tool calls, as said above.

## We run it on abp.io

In December we connected AI agents to the admin application behind abp.io, the one our team uses to look after customers and licenses. A colleague can now ask a question such as "which licenses ended last month and were not renewed?" in a chat window and get an answer from live data, with the permissions of the account the agent is connected with and with every call in the audit log.

The agents live in Volobox, our own internal AI workspace. Volobox keeps one shared connection to each server, so abp.io sees every question as the account that made that connection. Our production setup therefore shows the permission check and the audit record on a single identity. The per-person picture is the one the two shop users showed above.

![Our setup on abp.io: Volobox signs in at a separate sign-in server and calls the MCP endpoint of the admin application, always as the same account. The endpoint calls existing services and one SQL query service in-process; the SQL service reaches only read-only views through a restricted login. Each call is written to the audit log](images/our-setup-on-abp-io.png)

The application services of the admin application were written for its pages, not for agents. We added the open source packages, opted a few of those services in, switched off the tools we did not want, and pointed the endpoint at our separate sign-in server. The first working version, with an agent answering questions on a test database, took an afternoon. The packages needed no change. On our side there was configuration and glue: a second authentication scheme for the endpoint, as the documentation describes for a separate sign-in server; one new entry in our sign-in server's own list of known client applications; a shorter lifetime for agent tokens; and a clearer text on the consent page.

What we observed, without writing code for it:

- Every existing POST, PUT and DELETE method stayed hidden from the agent, because we did not turn off the approval of any of them. One GET method that writes was offered; lesson 3 below has that story.
- Each call is in the audit log with the account, the client and the name of the tool.
- A token issued for the agent endpoint was not accepted by the normal API of the same application.
- A tool we switched off answers a call by name with a readable refusal.

It went live this month, so we cannot say much yet about long-term use.

### The one tool we added ourselves

We also wanted agents to answer questions that no existing method was written for. So we added one more tool, which runs a read-only SQL query.

**This tool is not part of Agent Tools.** It is one application service in the abp.io code, with a permission of its own.

What the packages made easy: because it is an ordinary application service, sign-in, the permission check and the audit record needed no extra code. We added the full query text to that record ourselves. One attribute gives the method a description for the model, marks it as read-only for clients, and turns its approval off, which is why it is offered over MCP:

```csharp
[AgentTool(ReadOnly = true, Idempotent = true, RequiresApproval = false, Description = "...")]
```

What took the time: making the database itself safe for it. The agent sees only generated read-only views that leave secret columns out. The query runs under a restricted database login. There are limits on time, rows, result size and parallel queries, and every query is audited in full. Hardening this took about a week and several rounds of independent review.

The tool layer was an afternoon. The database safety was the real work.

A framework can give you who is calling, what they may do and a record of what happened. It does not make an unsafe capability safe.

## Five things we learned

### 1. Existing methods worked as tools on the first day. The work was choosing which to keep.

We wrote no code for the agent to get started. The services behind the admin pages became tools as they were, and in our first test, on test data, an existing list method with good filters answered one business question correctly. The effort went into deciding which methods an agent should have. The next three lessons come from that reading and from our tests.

**What to do:** start with a narrow include and add services one by one. Review the tool list before you go live.

### 2. An agent believes a method name.

One of our dashboard methods has "churn rate" in its name and measures something else. In our tests one agent noticed the mismatch after more than a dozen probing calls. Two others trusted the name and gave a wrong answer. We switched that tool off for agents.

**What to do:** write descriptions for the model. Without one, the tool gets a generated sentence that only repeats the method name:

```text
Calls BookAppService.Get (GET api/app/book/{id}).
```

A description on the interface says what the method does:

```csharp
[Description("Lists books whose name contains the filter text.")]
Task<PagedResultDto<BookDto>> GetListAsync(GetBooksInput input);
```

### 3. A method called "Get" can write.

The default rule treats an HTTP GET as a safe read. During review we found a "Get" method that creates a record as a side effect. By the rule it was a read tool, and it was offered to the agent. We switched it off.

**What to do:** read the body of every method you expose, once. Exclude the exceptions with `[DisableAgentTool]` on the method or in the policy.

### 4. Results designed for a full administrator can hold more than an agent should read.

Some methods returned sensitive fields together with the data we wanted. A permission check does not help here: the user is allowed to call the method. The policy works per tool and does not filter fields, so we switched those tools off.

**What to do:** review what each exposed method returns, and who may call it. Expose little.

### 5. The agent needs definitions as well as data.

We asked how many active customers we have and got three different numbers, each from a different reading of the word "active". The cause was on our side: we had never written the definition down in a place the agent could read.

We put our business definitions into the tool description and told the agent to state which definition it used in every answer. On a test set of sixteen made-up organizations, the agents then applied them. We do not claim the problem is solved.

**What to do:** treat a tool description as the place for the meaning of your terms.

The access checks were the part we did not have to build.

## Try it yourself

Agent Tools is five open source packages on nuget.org. You install two of them; the [documentation](https://abp.io/docs/11.1/framework/infrastructure/artificial-intelligence/agent-tools) lists the rest. The steps name three projects of an ABP solution: the host that runs your application services, the host that runs the OpenIddict server (often the same one), and the `DbMigrator`, a console project in ABP's layered solution template that applies database migrations and seeds data. ABP's single-layer template has one project for all three.


**You need ABP 11.1 or later.** Check this first: on an older version the install command does not add the package, even though it reports success. If 11.1 is still a preview when you read this, create your solution on the stable version and run `abp switch-to-preview`.

1. In the folder of the host project that runs your application services:

   ```bash
   abp add-package Volo.Abp.AgentTools.Mcp
   ```

   This adds the package reference and the module dependency. The endpoint is mapped at `/mcp`.

2. In the folder of the host that runs your OpenIddict server, and again in the folder of the `DbMigrator`:

   ```bash
   abp add-package Volo.Abp.OpenIddict.AgentTools
   ```

   If one host does both jobs, it is the project from step 1; the `DbMigrator` still needs the package. A single-layer application has only the one project.

3. Set `App:SelfUrl`, the public URL of your application, in the `appsettings.json` of the `DbMigrator`. The layered template does not have it there, and without it the scope for the endpoint is not created.

4. Register a client: put the section below into the `appsettings.json` of the `DbMigrator` and run the `DbMigrator`. A single-layer application has no `DbMigrator`: put the section into the `appsettings.json` of the application and run `dotnet run --migrate-database` in its folder.

   ```json
   {
     "AgentTools": {
       "Mcp": {
         "Clients": {
           "claude-code": {
             "DisplayName": "Claude Code",
             "RedirectUris": [ "http://localhost:33418/callback" ]
           }
         }
       }
     }
   }
   ```

5. Connect the agent. For Claude Code it is one command, followed by a sign-in in the browser with a consent page:

   ```bash
   claude mcp add --transport http --client-id claude-code --callback-port 33418 my-app https://app.example.com/mcp
   ```

If you prefer the plain .NET CLI, use `dotnet add package <name> --version <your ABP version>` and add the module to the `DependsOn` attribute by hand. While 11.1 is a preview, the command needs the `--version` argument.

Documentation: [the MCP endpoint](https://abp.io/docs/11.1/framework/infrastructure/artificial-intelligence/agent-tools/mcp), [OpenIddict setup](https://abp.io/docs/11.1/framework/infrastructure/artificial-intelligence/agent-tools/openiddict) and [security notes](https://abp.io/docs/11.1/framework/infrastructure/artificial-intelligence/agent-tools/security).

Choose what to expose in the host's module. You can include by service type, by namespace or by remote service name, and exclude again:

```csharp
Configure<AbpAgentToolOptions>(options =>
{
    options.IncludedServiceTypes.Add(type => type.Namespace == "MyProjectName.Books");
    options.ExcludedServiceTypes.Add(type => type == typeof(IReportAppService));
});
```

To keep a single method out, mark it with `[DisableAgentTool]`. To check the result before you connect an agent, read `IAgentToolCatalog.Tools`, and `Skipped` for what was left out and why.

We checked the package setup on a layered MVC application, and the connection from Claude Code on a single-layer demo application. We have not tried every template. If your API host validates tokens of a separate sign-in server with JwtBearer, the endpoint needs an authentication scheme of its own; the MCP endpoint page has the section. We have compiled that setup from the documentation and used it on abp.io, but have not run it on a tiered ABP template. Before you go to production, go through the checklist on the security notes page.

### If you manage many tenants

The open source packages have one policy for the whole application, read at startup. The commercial [Agent Tools module](https://abp.io/docs/11.1/modules/agent-tools) (ABP Team license or higher) stores the policy per host and per tenant and adds a management page where an administrator changes it without a restart. The open source packages do not need it.

![The Agent tools management page of the commercial module for one tenant of the demo application: ten tools with switches for Enabled and Requires approval; five tools are hidden from MCP](images/agent-tools-management-page.png)

## Conclusion

For our existing methods, the security layer for agents was the one the application already had. The SQL tool was the exception, and it took real work. The rest of our time went to the questions that were left: which methods to offer, what their names promise, what they return and what our own words mean.

An agent is only as safe as the application under it. If your application already knows who may do what, the agent can know it too.
