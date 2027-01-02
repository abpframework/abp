```json
//[doc-seo]
{
    "Description": "Learn the structure, options, configuration and publishing of the ABP React application template, a free single-layer solution with an ASP.NET Core backend."
}
```

# React Application Template

The `app-react` template creates an ASP.NET Core backend in a single project and a React application. It uses only open source packages and needs no license.

```bash
abp new Acme.BookStore -t app-react -csf
```

See [Get Started](../../get-started/index.md) for the requirements and for starting with a coding agent.

## What Is Included

* Login, registration, password reset and profile pages
* Management pages for users, roles, permissions, tenants, features and email settings
* [Multi-tenancy](../../framework/architecture/multi-tenancy/index.md)
* English and Turkish texts, light and dark themes
* Swagger UI, logging and a health check
* Tests that run the whole backend in memory

The pages are normal files of your application, so you can change all of them. The backend of these features comes from the [ABP modules](../../modules/index.md) as NuGet packages.

## Options

| Option | Description |
| --- | --- |
| `-csf` | Creates the solution in a new folder. |
| `-o <folder>` | The folder to create the solution in. Default: the current folder. |
| `-dbms <name>` | The database: `SQLite` (default), `SqlServer`, `MySQL` or `PostgreSQL`. |
| `-cs "<text>"` | The connection string of the database. |
| `--admin-password <password>` | The initial password of the `admin` user. |
| `--no-multi-tenancy` | Turns multi-tenancy off. |
| `--skip-initial-tasks` | Only creates the files. Run `etc/scripts/initialize-solution.ps1` later to install the packages and create the database. |

For example, with PostgreSQL:

```bash
abp new Acme.BookStore -t app-react -csf -dbms PostgreSQL -cs "Host=localhost;Database=BookStore;Username=postgres;Password=<password>"
```

The template always uses React and [Entity Framework Core](../../framework/data/entity-framework-core/index.md).

## Solution Structure

```text
Acme.BookStore/
├── AGENTS.md                 Commands and rules, for you and your coding agent
├── Acme.BookStore/           Backend
│   ├── Data/                 DbContext, database migration and initial data
│   ├── Entities/
│   ├── Localization/         Texts, one JSON file for each language
│   ├── Migrations/
│   ├── Permissions/
│   ├── Services/             Application services and their DTOs
│   └── BookStoreModule.cs    Modules and configuration
├── Acme.BookStore.Tests/
├── etc/scripts/
└── react/                    React application, see the React UI document
```

[Application services](../../framework/architecture/domain-driven-design/application-services.md) become HTTP APIs [automatically](../../framework/api-development/auto-controllers.md): `BookAppService.GetListAsync` is available as `GET /api/app/book`. The [React UI](../../framework/ui/react/index.md) document explains how to call it from a page.

## Commands

| Command | Folder | Description |
| --- | --- | --- |
| `dotnet run` | `Acme.BookStore/` | Starts the backend. Its address is in `Properties/launchSettings.json`. Swagger UI is at `/swagger`. |
| `npm run dev` | `react/` | Starts the React application at <http://localhost:5173>. |
| `dotnet test` | the solution | Runs the backend tests. |
| `npm run build` | `react/` | Checks the types and builds the React application. |
| `npm run lint` | `react/` | Checks the code style. |
| `npm run test` | `react/` | Runs the React tests. |

After you change the entities, stop the backend and run these in the `Acme.BookStore/` folder:

```bash
dotnet ef migrations add Added_Books
dotnet run --migrate-database
```

> Use `--migrate-database` instead of `dotnet ef database update`. It also adds the initial data and gives new permissions to the `admin` role.

## Authentication

The browser sees the backend and the React application at the same address. In development, Vite forwards the `/api` requests to the backend. In production, the backend serves the React files.

So the user logs in with a cookie. There are no access tokens to store or renew in the browser, and no CORS settings. The requests that change data carry an [anti-forgery token](../../framework/infrastructure/csrf-anti-forgery.md), which `react/src/lib/api.ts` adds.

If a mobile application or another system should call your APIs with access tokens, add the [OpenIddict module](../../modules/openiddict.md).

## Configuration

* **Multi-tenancy**: change `IsMultiTenant` in the module class. The React application follows it.
* **Languages**: add the language to `AbpLocalizationOptions` in the module class and its JSON file to the `Localization` folder.
* **Emails**: in development, emails are written to the log instead of being sent. In production, enter the mail server on the *Settings* page.

## Know Before Production

* **Background jobs wait in memory.** The jobs that have not finished are lost when the application stops, and each instance of the application has its own queue. For work that must not be lost, keep its state in an entity and continue from there.
* **Audit logs are written to the application log**, not to the database.
* **SQLite allows a single writer**, so the template turns database transactions off for it. Use another database for applications with many users.

## Publishing

```bash
dotnet publish Acme.BookStore -c Release
```

The output contains the backend and the built React application. You can host it like any other ASP.NET Core application. Set these values, for example as environment variables:

| Variable | Value |
| --- | --- |
| `App__SelfUrl` | The public address of the application. It is used in the links of the emails. |
| `ConnectionStrings__Default` | The connection string of the production database. |
| `StringEncryption__DefaultPassPhrase` | Your own secret text. Encrypted settings, such as the password of the mail server, can not be read after it changes. |

Then create the database by running the published application once with `--migrate-database`, and change the password of the `admin` user.

The health check is at `/health-status`. If you run the application in containers or on more than one server, [keep the data protection keys in a shared place](https://learn.microsoft.com/aspnet/core/security/data-protection/configuration/overview). Otherwise the users have to log in again after a restart.

## Having the Source Code of a Module

The backend of the modules comes as NuGet packages. If you need to change it, for example for the tenant management module, run this in the solution folder:

```bash
abp import-module Volo.Abp.TenantManagement
```

The command does not change your application. It writes the source code of the module and an `IMPORT.md` file to the `.abp-import` folder. Ask your coding agent to follow that file: it moves the code into your project and removes the packages.

## See Also

* [Book Store Tutorial with React](../../tutorials/book-store-react/index.md)
* [React UI](../../framework/ui/react/index.md)
* [Application Modules](../../modules/index.md)
* [Solution Template Selection Guide](../guide.md)
