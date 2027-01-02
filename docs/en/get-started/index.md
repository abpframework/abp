```json
//[doc-seo]
{
    "Description": "Create an ABP application with a React UI by describing it to your coding agent, or with a single ABP CLI command."
}
```

# Get Started

Tell your coding agent what you want to build, or create the application yourself with a single command. Both ways give you the same solution: an ASP.NET Core backend and a React application that uses only open source packages. You don't need an account or a license.

## Start with a Coding Agent

### 1. Install the ABP plugin

The plugin teaches your agent how to create and develop ABP applications.

**Claude Code**: run this in a terminal. The desktop app and the VS Code extension use the same installation.

```bash
claude plugin install abp --marketplace abpframework/abp-skills
```

**Codex**: run these in a terminal. They need the [Codex CLI](https://developers.openai.com/codex/cli), also if you use the desktop app.

```bash
codex plugin marketplace add abpframework/abp-skills
codex plugin add abp@abpframework
```

For Cursor and VS Code / Copilot, see the [plugin repository](https://github.com/abpframework/abp-skills#install).

Start a new session in your agent after the installation.

### 2. Describe your application

Open an empty folder in your agent and write what you want to build:

> Build a small bookshop application with ABP and a React UI. Use SQLite.

The agent asks for your permission to install the missing tools, creates the solution, builds the first feature and runs the application. It tells you the address and how to log in.

### 3. Continue

Ask for the next feature in the same way:

> Add suppliers with a management page. Only administrators may delete them.

The solution has an `AGENTS.md` file with its commands and rules, so your agent knows how to work on it.

## Start with the ABP CLI

You need:

* [.NET SDK](https://dotnet.microsoft.com/download) 11.0
* [Node.js](https://nodejs.org) 22.12 or later
* [PowerShell](https://learn.microsoft.com/powershell/scripting/install/installing-powershell) (`pwsh`) on macOS and Linux

Install the [ABP CLI](../cli/index.md) and create a solution:

```bash
dotnet tool install -g Volo.Abp.Studio.Cli
abp new Acme.BookStore -t app-react -csf
```

The command installs the packages and creates a SQLite database. To use another database, see [the options of the template](../solution-templates/react-application/index.md#options).

Start the backend:

```bash
cd Acme.BookStore/Acme.BookStore
dotnet run
```

Start the React application in a second terminal:

```bash
cd Acme.BookStore/react
npm run dev
```

Open <http://localhost:5173> and log in as `admin`. The password is in the `Acme.BookStore/Data/BookStoreDbMigrationService.cs` file. Change it before you publish the application.

You now have an application with login, registration, user, role, tenant and settings pages.

## Next Steps

* [Book Store Tutorial](../tutorials/book-store-react/index.md): build a small application in four short parts.
* [React Application](../solution-templates/react-application/index.md): the structure of the solution, its configuration and publishing it.
* [React UI](../framework/ui/react/index.md): add a page, call the backend, check permissions and localize texts.
* The backend: [entities](../framework/architecture/domain-driven-design/entities.md), [application services](../framework/architecture/domain-driven-design/application-services.md), [authorization](../framework/fundamentals/authorization/index.md) and [multi-tenancy](../framework/architecture/multi-tenancy/index.md).

## Other Solution Templates

These templates have more layers, services and UI options. They need an ABP license:

* [Single-Layer Solution](single-layer-web-application.md)
* [Layered Solution](layered-web-application.md)
* [Microservice Solution](microservice.md)

See the [Solution Template Selection Guide](../solution-templates/guide.md) to compare them.

ABP can also be used in other types of applications:

* [Empty ASP.NET Core Application](empty-aspnet-core-application.md)
* [MAUI Application](maui.md)
* [WPF Application](wpf.md)
* [Console Application](console.md)
