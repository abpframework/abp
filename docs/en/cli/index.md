```json
//[doc-seo]
{
    "Description": "Discover how to install and use the new ABP CLI for streamlined operations in ABP-based solutions, enhancing your development experience!"
}
```

# ABP CLI

ABP CLI (Command Line Interface) is a command line tool to perform some common operations for ABP based solutions or [ABP Studio](../studio/index.md) features.

This document describes `Volo.Abp.Studio.Cli`, the ABP CLI package that works with the ABP Studio template system. Modern templates, including React UI support, are available through this package. If you need to run the classic `Volo.Abp.Cli`, pass `--old` at the end of the command.

## Installation

ABP CLI is a [dotnet global tool](https://docs.microsoft.com/en-us/dotnet/core/tools/global-tools). Install it using a command line window:

```bash
dotnet tool install -g Volo.Abp.Studio.Cli
```

To update an existing installation:

```bash
dotnet tool update -g Volo.Abp.Studio.Cli
```

## Global Options

While each command may have a set of options, there are some global options that can be used with any command:

- `--skip-cli-version-check` or `-scvc`: Skips checking the latest version of the ABP CLI. If you don't specify, it will check the latest version and shows a warning message if there is a newer version of the ABP CLI.
- `--skip-extension-version-check` or `-sevc`: Skips checking the latest version of the ABP CLI extensions. If you don't specify, it will check the latest version and download the latest version if there is a newer version of the ABP CLI extensions.
- `--old`: ABP CLI has two variations: `Volo.Abp.Studio.Cli` and `Volo.Abp.Cli`. New features and templates are added to `Volo.Abp.Studio.Cli`. If you want to use the old version, use this option **at the end of your commands**. For example, `abp new Acme.BookStore --old`.
- `--help` or `-h`: Shows help for the specified command.

## Commands

Here is the list of all available commands before explaining their details:

- [help](../cli#help): Shows help on the usage of the ABP CLI.
- [cli](../cli#cli): Update or remove ABP CLI.
- [new](../cli#new): Generates a new solution based on the ABP [startup templates](../solution-templates/index.md). Use `--modern` to create solutions with the modern template system and React UI.
- [new-module](../cli#new-module): Generates a new module based on the given template. Use `--modern` to use modern module templates.
- [new-package](../cli#new-package): Generates a new package based on the given template.
- [update](../cli#update): Automatically updates all ABP related NuGet and NPM packages in a solution.
- [clean](../cli#clean): Deletes all `BIN` and `OBJ` folders in the current folder.
- [clean-logs](../cli#clean-logs): Delete all `*logs.txt` files in the current folder and its subfolders.
- [add-package](../cli#add-package): Adds an ABP package to a project.
- [add-package-ref](../cli#add-package-ref): Adds package to given project.
- [install-module](../cli#install-module): Adds a [multi-package application module](../modules/index.md) to a given module.
- [install-local-module](../cli#install-local-module): Installs a local module to given module.
- [list-modules](../cli#list-modules): Lists names of application modules.
- [list-templates](../cli#list-templates): Lists the names of available templates to create a solution.
- [get-source](../cli#get-source): Downloads the source code of a module.
- [add-source-code](../cli#add-source-code): Downloads the source code and replaces package references with project references.
- [init-solution](../cli#init-solution): Creates ABP Studio configuration files for a given solution.
- [kube-connect](../cli#kube-connect): Connects to Kubernetes environment. (*Available for* ***Business*** *or higher licenses*)
- [kube-intercept](../cli#kube-intercept): Intercepts a service running in Kubernetes environment. (*Available for* ***Business*** *or higher licenses*)
- [list-module-sources](../cli#list-module-sources): Lists the remote module sources.
- [add-module-source](../cli#add-module-source): Adds a remote module source.
- [delete-module-source](../cli#delete-module-source): Deletes a remote module source.
- [generate-proxy](../cli#generate-proxy): Generates client side proxies to use HTTP API endpoints.
- [remove-proxy](../cli#remove-proxy): Removes previously generated client side proxies.
- [switch-to-preview](../cli#switch-to-preview): Switches to the latest preview version of the ABP.
- [switch-to-nightly](../cli#switch-to-nightly): Switches to the latest [nightly builds](../release-info/nightly-builds.md) of the ABP related packages on a solution.
- [switch-to-stable](../cli#switch-to-stable): Switches to the latest stable versions of the ABP related packages on a solution.
- [switch-to-local](../cli#switch-to-local): Changes NuGet package references on a solution to local project references.
- [upgrade](../cli#upgrade): It converts the application to use pro modules.
- [translate](../cli#translate): Simplifies to translate localization files when you have multiple JSON [localization](../framework/fundamentals/localization.md) files in a source control repository.
- [login](../cli#login): Authenticates on your computer with your [abp.io](https://abp.io/) username and password.
- [login-info](../cli#login-info): Shows the current user's login information.
- [logout](../cli#logout): Logouts from your computer if you've authenticated before.
- [bundle](../cli#bundle): Generates script and style references for ABP Blazor and MAUI Blazor project.
- [install-libs](../cli#install-libs): Install NPM Packages for MVC / Razor Pages and Blazor Server UI types.
- [clear-download-cache](../cli#clear-download-cache): Clears the templates download cache.
- [check-extensions](../cli#check-extensions): Checks the latest version of the ABP CLI extensions.
- [install-old-cli](../cli#install-old-cli): Installs old ABP CLI.
- [mcp-studio](../cli#mcp-studio): Starts ABP Studio MCP bridge for AI tools (requires ABP Studio running).
- [generate-razor-page](../cli#generate-razor-page): Generates a page class that you can use it in the ASP NET Core pipeline to return an HTML page.
- [generate-jwks](../cli#generate-jwks): Generates an RSA key pair (JWKS public key + PEM private key) for OpenIddict `private_key_jwt` client authentication.
- [mcp](../cli#mcp): Runs a local MCP bridge to the ABP.IO MCP service, so AI coding assistants can search the ABP documentation, articles, support questions and source code.
- [test](../cli#test): Runs the ABP Studio UI/UX Test or Security Test of a solution, or sets a GitHub repository up to run them on CI.
- [modernize](../cli#modernize): Upgrades a solution to a newer ABP version, or switches its database provider, with the AI agent of ABP Studio.

### help

Shows basic usages of the ABP CLI.

Usage:

```bash
abp help [command-name]
```

Examples:

```bash
abp help        # Shows a general help.
abp help new    # Shows help about the "new" command.
```

### cli

Update or remove ABP CLI.

Usage:

```bash
abp cli [command-name]
```

Examples:

```bash
abp cli update
abp cli update --preview
abp cli update --version 1.0.0
abp cli remove
abp cli check-version
abp cli clear-cache
```

### new

Generates a new solution based on the ABP [startup templates](../solution-templates). See [new solution create sample commands](new-command-samples.md).

The `new` command uses the ABP Studio template system by default. Add `--modern` to create a solution from the modern template system. Modern templates are React-first and are not available through the classic CLI (`--old`).

Usage:

```bash
abp new <solution-name> [options]
```

Examples:

```bash
abp new Acme.BookStore --template app-react
```

- `Acme.BookStore` is the solution name here.
- Common convention is to name a solution is like *YourCompany.YourProject*. However, you can use different naming like *YourProject* (single level namespacing) or *YourCompany.YourProduct.YourModule* (three levels namespacing).

For more samples, go to [ABP CLI Create Solution Samples](new-command-samples.md)

#### Options

- `--template` or `-t`: Specifies the template name. Default template name is `app`, or `app-react` if you have no ABP license. Available templates:
  - **`empty`**: Empty solution template.
  - **`app-react`**: Single-layer application with a React UI. It is free and uses only open source packages. See [its options](../solution-templates/react-application/index.md#options).
  - **`app`**: Application template. Additional options:
    - `--ui-framework` or `-u`: Specifies the UI framework. Default framework is `mvc`. Available frameworks:
      - `mvc`: ASP.NET Core MVC. There are some additional options for this template:
        - `--tiered`: Creates a tiered solution where Web and Http API layers are physically separated. If not specified, it creates a layered solution which is less complex and suitable for most scenarios. (*Available for* ***Team*** *or higher licenses*)
      - `angular`: Angular UI. There are some additional options for this template:
        - `--tiered`: The Auth Server project comes as a separate project and runs at a different endpoint. It separates the Auth Server from the API Host application. If not specified, you will have a single endpoint in the server side. (*Available for* ***Team*** *or higher licenses*)
        - `--progressive-web-app` or `-pwa`: Specifies the project as Progressive Web Application.
      - `blazor-webapp`: Blazor Web App UI. There are some additional options for this template:
        - `--tiered`: The Auth Server and the API Host project comes as separate projects and run at different endpoints. It has 3 startup projects: *HttpApi.Host*, *AuthServer* and *Blazor* and each runs on different endpoints. If not specified, you will have a single endpoint for your web project.
        - `--progressive-web-app` or `-pwa`: Specifies the project as Progressive Web Application.
      - `blazor`: Blazor UI. There are some additional options for this template:
        - `--tiered`: The Auth Server project comes as a separate project and runs at a different endpoint. It separates the Auth Server from the API Host application. If not specified, you will have a single endpoint in the server side. (*Available for* ***Team*** *or higher licenses*)
        - `--progressive-web-app` or `-pwa`: Specifies the project as Progressive Web Application.
      - `blazor-server`: Blazor Server UI. There are some additional options for this template:
        - `--tiered`: The Auth Server and the API Host project comes as separate projects and run at different endpoints. It has 3 startup projects: *HttpApi.Host*, *AuthServer* and *Blazor* and and each runs on different endpoints. If not specified, you will have a single endpoint for your web project. (*Available for* ***Team*** *or higher licenses*)
      - `maui-blazor`: Blazor Maui UI (*Available for* ***Team*** *or higher licenses*). There are some additional options for this template:
        - `--tiered`: The Auth Server and the API Host project comes as separate projects and run at different endpoints. It has 3 startup projects: *HttpApi.Host*, *AuthServer* and *Blazor* and and each runs on different endpoints. If not specified, you will have a single endpoint for your web project.
      - `react`: React SPA UI. Only available when `--modern` flag is used. See [Modern Templates](#modern-templates) below.
      - `no-ui`: Without UI. No front-end layer will be created. There are some additional options for this template:
        - `--tiered`: The Auth Server project comes as a separate project and runs at a different endpoint. It separates the Auth Server from the API Host application. If not specified, you will have a single endpoint in the server side. (*Available for* ***Team*** *or higher licenses*)
    - `--blazor-ui-library` or `-bul`: Specifies the Blazor UI component library. Only used when a Blazor UI framework is selected. Default library is `mudblazor`. Available libraries:
      - `mudblazor`: MudBlazor.
      - `blazorise`: Blazorise.
    - `--mobile` or `-m`: Specifies the mobile application framework. Default value is `none`. Available frameworks:
      - `none`: Without any mobile application.
      - `react-native`: React Native. This mobile option is only available for active **license owners**.
      - `maui`: MAUI. This mobile option is only available for ABP. (*Available for* ***Team*** *or higher licenses*). Not supported with `--modern`.
    - `--database-provider` or `-d`: Specifies the database provider. Default provider is `ef`. Available providers:
      - `ef`: Entity Framework Core.
      - `mongodb`: MongoDB.
    - `--connection-string` or `-cs`:  Overwrites the default connection strings in all `appsettings.json` files. The default connection string is `Server=localhost;Database=MyProjectName;Trusted_Connection=True` for EF Core and it is configured to use the SQL Server. If you want to use the EF Core, but need to change the DBMS, you can change it as [described here](../framework/data/entity-framework-core/other-dbms.md) (after creating the solution). **Note:** When specifying the connection string, make sure to enclose it in double quotes, for example: `--connection-string "Server=localhost;Database=MyProjectName;Trusted_Connection=True"`.
    - `--skip-migrations` or `-sm`: Skips the creating initial database migration step.
    - `--skip-migrator` or `-smr`: Skips the run database migrator step.
    - `--public-website`: Public Website is a front-facing website for describing your project, listing your products and doing SEO for marketing purposes. Users can login and register on your website with this website. This option is only included in PRO templates.
      - `--without-cms-kit`: When you add a public website to your solution, it automatically includes the [CmsKit](./../modules/cms-kit-pro/index.md) module. If you don't want to include *CmsKit*, you can use this parameter.
    - `--separate-tenant-schema`: Creates a different DbContext for tenant schema. If not specified, the tenant schema is shared with the host schema. This option is only included in PRO templates.
    - `--sample-crud-page` or `-scp`: It adds the [BookStore](./../tutorials/book-store/index.md) sample to your solution.
    - `--theme` or `-th`: Specifies the theme. Default theme is `leptonx`. Available themes:
      - `leptonx`: LeptonX Theme. (*Available for* ***Team*** *or higher licenses*)
      - `leptonx-lite`: LeptonX-Lite Theme.
      - `basic`: Basic Theme.
    - `--use-open-source-template` or `-uost`: Uses the open-source template. (*Available for* ***Team*** *or higher licenses*)
  - **`app-nolayers`**: Single-layer application template. Additional options:
    - `--ui-framework` or `-u`: Specifies the UI framework. Default framework is `mvc`. Available frameworks:
      - `mvc`: ASP.NET Core MVC. There are some additional options for this template:
      - `angular`: Angular UI. There are some additional options for this template:
      - `blazor`: Blazor UI. There are some additional options for this template:
      - `blazor-server`: Blazor Server UI. There are some additional options for this template:
      - `react`: React SPA UI. Only available when `--modern` flag is used. See [Modern Templates](#modern-templates) below.
      - `no-ui`: Without UI. No front-end layer will be created. There are some additional options for this template:
    - `--blazor-ui-library` or `-bul`: Specifies the Blazor UI component library. Only used when a Blazor UI framework is selected. Default library is `mudblazor`. Available libraries:
      - `mudblazor`: MudBlazor.
      - `blazorise`: Blazorise.
    - `--database-provider` or `-d`: Specifies the database provider. Default provider is `ef`. Available providers:
      - `ef`: Entity Framework Core.
      - `mongodb`: MongoDB.
    - `--connection-string` or `-cs`:  Overwrites the default connection strings in all `appsettings.json` files. The default connection string is `Server=localhost;Database=MyProjectName;Trusted_Connection=True` for EF Core and it is configured to use the SQL Server. If you want to use the EF Core, but need to change the DBMS, you can change it as [described here](../framework/data/entity-framework-core/other-dbms.md) (after creating the solution). **Note:** When specifying the connection string, make sure to enclose it in double quotes, for example: `--connection-string "Server=localhost;Database=MyProjectName;Trusted_Connection=True"`.
    - `--skip-migrations` or `-sm`: Skips the creating initial database migration step.
    - `--skip-migrator` or `-smr`: Skips the run database migrator step.
    - `--sample-crud-page` or `-scp`: It adds the [BookStore](./../tutorials/book-store/index.md) sample to your solution.
    - `--theme`: Specifies the theme. Default theme is `leptonx`. Available themes:
      - `leptonx`: LeptonX Theme. (*Available for* ***Team*** *or higher licenses*)
      - `leptonx-lite`: LeptonX-Lite Theme.
      - `basic`: Basic Theme.
    - `--use-open-source-template` or `-uost`: Uses the open-source template. (*Available for* ***Team*** *or higher licenses*)
  - **`microservice`**: Microservice solution template (*Available for* ***Business*** *or higher licenses*). Additional options:
    - `--ui-framework` or `-u`: Specifies the UI framework. Default framework is `mvc`. Available frameworks:
      - `mvc`: ASP.NET Core MVC. There are some additional options for this template:
      - `angular`: Angular UI. There are some additional options for this template:
      - `blazor`: Blazor UI. There are some additional options for this template:
      - `blazor-server`: Blazor Server UI. There are some additional options for this template:
      - `maui-blazor`: Blazor Maui UI. There are some additional options for this template:
      - `react`: React SPA + React Admin Console. Only available when `--modern` flag is used. See [Modern Templates](#modern-templates) below.
      - `no-ui`: Without UI. No front-end layer will be created. There are some additional options for this template:
    - `--blazor-ui-library` or `-bul`: Specifies the Blazor UI component library. Only used when a Blazor UI framework is selected. Default library is `mudblazor`. Available libraries:
      - `mudblazor`: MudBlazor.
      - `blazorise`: Blazorise.
    - `--mobile` or `-m`: Specifies the mobile application framework. Default value is `none`. Available frameworks:
      - `none`: Without any mobile application.
      - `react-native`: React Native.
      - `maui`: MAUI. Not supported with `--modern`.
    - `--database-provider` or `-d`: Specifies the database provider. Default provider is `ef`. Available providers:
      - `ef`: Entity Framework Core.
      - `mongodb`: MongoDB.
    - `--theme`: Specifies the theme. Default theme is `leptonx`. Available themes:
      - `leptonx`: LeptonX Theme.
      - `basic`: Basic Theme.
    - `--public-website`: Public Website is a front-facing website for describing your project, listing your products and doing SEO for marketing purposes. Users can login and register on your website with this website. This option is only included in PRO templates.
    - `--no-grafana-dashboard` or `-ngd`: Does not add example Grafana Dashboard to the solution.
- `--modern`: Uses the modern variant of the selected template. Modern templates are React-first and use a different template source shipped with ABP Studio, instead of NuGet extension packages. See [Modern Templates](#modern-templates) below.
- `--output-folder` or `-o`: Specifies the output folder. Default value is the current directory.
- `--local-framework-ref` or `-lfr`: Uses local projects references to the ABP framework instead of using the NuGet packages. It tries to find the paths from `ide-state.json`. The file is located at `%UserProfile%\.abp\studio\ui\ide-state.json` (for Windows) and `~/.abp/studio/ui/ide-state.json` (for MAC).
- `--create-solution-folder` or `-csf`: Specifies if the project will be in a new folder in the output folder or directly the output folder.
- `--database-management-system` or `-dbms`: Sets the database management system. Default is **SQL Server**. Supported DBMS's:
  - `SqlServer`
  - `MySQL`
  - `PostgreSQL`
  - `SQLite`  (`app` & `app-nolayers`)
  - `Oracle` (`app` & `app-nolayers`)
  - `Oracle-Devart`  (`app` & `app-nolayers`)
- `--dont-run-install-libs`: Skip installing client side packages.
- `--dont-run-bundling`: Skip bundling for Blazor packages.
- `--no-kubernetes-configuration` or `-nkc`: Skips the Kubernetes configuration files.
- `--no-social-logins` or `-nsl`: Skips the social login configuration.
- `--no-multi-tenancy`: Disables multi-tenancy support in the generated solution.
- `--no-tests` or `-ntp`: Does not add test projects.
- *Module Options*: You can skip some modules if you don't want to add them to your solution, or include if you want them (*Available for* ***Team*** *or higher licenses*). Available commands:
  - `-no-saas`: Skips the Saas module.
  - `-no-gdpr`: Skips the GDPR module.
  - `-no-openiddict-admin-ui`: Skips the OpenIddict Admin UI module.
  - `-no-audit-logging`: Skips the Audit Logging module.
  - `-no-language-management`: Skips the Language Management module.
  - `-no-text-template-management`: Skips the Text Template Management module.
  - `-file-management`: Includes the File Management module.
  - `-chat`: Includes the Chat module.
  - `--ai-management`: Includes the AI Management module.
  - `--ai-providers`: Specifies AI providers (comma-separated). Available values: `Ollama`, `OpenAI`. Requires `--ai-management`.
- `--legacy`: Generates a classic solution. The `--blazor-ui-library` option isn't used with `--legacy`.
  - `trust-version`: Trusts the user's version and does not check if the version exists or not. If the template with the given version is found in the cache, it will be used, otherwise throws an exception.

##### Modern Template Options

The following options apply only when `--modern` is used:

| Option | Description | Templates |
| --- | --- | --- |
| `--shadcn-theme <theme>` | Sets the shadcn/ui color theme for the generated React apps. See [Shadcn Theme Values](#shadcn-theme-values). | all `--modern` templates |
| `--admin-password <password>` | Sets the initial admin user password. | all `--modern` templates |
| `--modular` | Generates a modular monolith variant. | `app-nolayers --modern` |
| `--services <list>` | Adds extra microservice names as a comma-separated list (for example, `Ordering,Shipping`). | `microservice --modern` |

#### Modern Templates

Add `--modern` to a supported template to use its modern variant. Modern templates use a different template source, shipped with ABP Studio, compared to classic templates that use NuGet extension packages. They are **React-first** and have a narrower set of supported options.

```bash
abp new Acme.BookStore --template app --modern
abp new Acme.BookStore --template app-nolayers --modern
abp new Acme.BookStore --template microservice --modern
```

| Template + `--modern`   | UI Framework                                               | Mobile                   |
| ----------------------- | ---------------------------------------------------------- | ------------------------ |
| `app --modern`          | `react` (default) or `no-ui`                               | `none` or `react-native` |
| `app-nolayers --modern` | `react` (default) or `no-ui`                               | `none` or `react-native` |
| `microservice --modern` | `react` (default, includes React Admin Console) or `no-ui` | `none` or `react-native` |

> Blazor, Angular, MVC, and MAUI Blazor UI frameworks are **not** supported with `--modern`. The `maui` mobile option is also not supported with `--modern`.
>
> Options that are not supported by a modern template are ignored with a warning in the CLI output.
>
> `--modern` can also be used with `--ready-config-path` (`-rcp`) and `--solution-history-id` (`-shi`). In these cases, the template in the JSON configuration or solution history record is mapped to its modern variant. See [Using Existing Configuration](new-command-samples.md#using-existing-configuration) for configuration-file and solution-history examples.

For `app --modern` and `app-nolayers --modern`, the generated solution includes a `react/` folder for your application. The ABP Admin Console is hosted by the backend through the `Volo.Abp.AdminConsole` package and is served from `/admin-console/`; there is no separate `apps/react-admin-console/` folder.

When using `--template microservice --modern`, the generated solution includes:

- `apps/react/` — React SPA (main user-facing application)
- `apps/react-admin-console/` — React Admin Console (administration interface)
- `apps/auth-server/` — OpenIddict authentication server
- `gateways/web/` — YARP reverse proxy for the React apps
- `gateways/mobile/` — Gateway for mobile apps (only when `--mobile` is set)

Two OpenIddict clients are automatically seeded: `MyProjectName_App` (React SPA) and `MyProjectName_AdminConsole` (React Admin Console).

Examples:

```bash
# Modern layered app with React UI
abp new Acme.BookStore --template app --modern

# Modern single-layer app with React UI
abp new Acme.BookStore --template app-nolayers --modern

# Modern microservice (React + React Admin Console)
abp new Acme.BookStore --template microservice --modern

# Modern microservice with no UI
abp new Acme.BookStore --template microservice --modern --ui-framework no-ui

# Modern single-layer modular monolith
abp new Acme.BookStore --template app-nolayers --modern --modular

# Modern microservice with PostgreSQL
abp new Acme.BookStore --template microservice --modern --database-management-system postgresql

# Modern microservice with additional services
abp new Acme.BookStore --template microservice --modern --services Ordering,Shipping

# Modern microservice with React Native mobile
abp new Acme.BookStore --template microservice --modern --mobile react-native
```

##### Shadcn Theme Values

Use `--shadcn-theme <theme>` with `--modern` templates:

- `slate` (default)
- `pink`
- `blue`
- `turquoise`
- `orange`
- `purple`

### new-module

Generates a new module.

```bash
abp new-module <module-name> [options]
```

Examples:

```bash
abp new-module Acme.BookStore -t module:ddd
```

#### options

- `--template` or `-t`: Specifies the template name. Default template name is `module:ddd`, which generates a DDD module. Module templates are provided by the main template, see their own startup template documentation for available modules. `empty:empty` and `module:ddd` template is available for all solution structure.
- `--modern`: Uses the modern variant of the selected module template.
- `--output-folder` or `-o`: Specifies the output folder. Default value is the current directory.
- `--target-solution` or `-ts`: If set, the new module will be added to the given solution. Otherwise the new module will added to the closest solution in the file system. If no solution found, it will throw an error.
- `--solution-folder` or `-sf`: Specifies the target folder in the [Solution Explorer](../studio/solution-explorer.md#folder)  virtual folder system.
- `--database-provider` or `-d`: Specifies the database provider. Default provider is `ef`. This option is only available if the module template supports it. You can add multiple values separated by commas, such as `ef,mongodb` if the module template supports it. Available providers:
  - `ef`: Entity Framework Core.
  - `mongodb`: MongoDB.
- `--ui-framework` or `-u`: Specifies the UI framework. This option is only available if the module template supports it. You can add multiple values separated by commas, such as `mvc,angular` if the module template supports it. Available frameworks:
  - `mvc`: ASP.NET Core MVC.
  - `angular`: Angular UI.
  - `blazor`: Blazor UI.
  - `blazor-server`: Blazor Server UI.
- `--blazor-ui-library` or `-bul`: Specifies the Blazor UI component library. Only used when a Blazor UI framework is selected. If not specified, the module uses the same library as the target solution, or `mudblazor` if the solution has no Blazor UI yet. Available libraries:
  - `mudblazor`: MudBlazor.
  - `blazorise`: Blazorise.

#### Modern Module Templates

Add `--modern` to use the modern module variant:

```bash
abp new-module Acme.BookStore.Orders --modern
abp new-module Acme.BookStore.Orders --modern -t module:ddd
abp new-module Acme.BookStore.Orders --modern -t module:standard
```

When the target solution itself is modern, the modern module variant is selected automatically even if `--modern` is not passed.

Options that are not supported by a modern module template are ignored with a warning in the CLI output.

### new-package

Generates a new package.

```bash
abp new-package [options]
```

Examples:

```bash
abp new-package --name Acme.BookStore.Domain --template lib.domain
```

#### options

- `--template` or `-t`: Specifies the template name. This parameter doesn't have a default value and must be set. Available templates and their sub-options:
  - `lib.class-library`
  - `lib.domain-shared`
    - `--add-localization`: Includes default localization configuration & language files.
  - `lib.domain`
    - `--add-settings`: Includes default settings configuration. 
    - `--add-db-properties`:  Includes the default Database Properties class. 
    - `--add-domain-shared`:  Includes an additional Domain Shared package.
  - `lib.application-contracts`
  - `lib.application`
    - `--add-mapperly`:  Adds Mapperly configuration. 
    - `--add-application-contracts`:  Includes an additional contracts package.
  - `lib.ef`
    - `--include-migrations`: Allows migration operations on this package.
    - `--connection-string-name`: Default value is the last part of the package's namespace (or package name simply).
    - `--connection-string`: Connection string value. The default value is null. You can set it later. **Note:** When specifying the connection string, make sure to enclose it in double quotes, for example: `--connection-string "Server=localhost;Database=MyProjectName;Trusted_Connection=True"`.
  - `lib.mongodb`
  - `lib.http-api`
  - `lib.http-api-client`
  - `lib.mvc`
    - `--add-mapperly`:  Adds Mapperly configuration.
  - `lib.blazor`
    - `--add-mapperly`:  Adds Mapperly configuration. 
    - `--add-menu-contributors`: Includes default menu contributors.
  - `lib.blazor-wasm`
  - `lib.blazor-server`
  - `host.http-api`
    - `--add-serilog`: Includes Serilog configuration.
    - `--add-swagger`: Includes Swagger configuration.
  - `host.mvc`
    - `--add-serilog`: Includes Serilog configuration.
    - `--add-swagger`: Includes Swagger configuration.
  - `host.blazor-wasm`
    - `--backend`: Name of the backend project in the module (not path).
  - `host.blazor-server`
  - `abp.console`
  - `csharp.console`
  - `csharp.library`
- `--module-file` or `-m`: If set, the new package will be added to the given module. Otherwise the new package will added to the closest module in the file system. If no module found, it will throw an error.
- `--name` or `-n`: Specifies the name of the package. If not set, a name based on the template type and module name will be generated.
- `--folder` or `-f`: Specifies the target folder in the target module's virtual folder system.

### update

Updating all ABP related packages can be tedious since there are many packages of the framework and modules. This command automatically updates all ABP related NuGet and NPM packages in a solution or project to the latest versions. You can run it in the root folder of your solutions.

Usage:

```bash
abp update [options]
```

- If you run in a directory with a .csproj file, it updates all ABP related packages of the project to the latest versions.
- If you run in a directory with a .sln file, it updates all ABP related packages of the all projects of the solution to the latest versions.
- If you run in a directory that contains multiple solutions in sub-folders, it can update all the solutions, including Angular projects.

Note that this command can upgrade your solution from a previous version, and also can upgrade it from a preview release to the stable release of the same version.

#### Options

- `--npm`: Only updates NPM packages.
- `--nuget`: Only updates NuGet packages.
- `--solution-path` or `-sp`: Specify the solution path. Use the current directory by default
- `--solution-name` or `-sn`: Specify the solution name. Search `*.sln` files in the directory by default.
- `--check-all`: Check the new version of each package separately. Default is `false`.
- `--version` or `-v`: Specifies the version to use for update. If not specified, latest version is used.
- `--leptonx-version` or `-lv`: Specifies the LeptonX version to use for update. If not specified, latest version or the version that is compatible with `--version` argument  is used.

### clean

Deletes all `BIN` and `OBJ` folders in the current folder.

Usage:

```bash
abp clean
```

### clean-logs

Delete all `*logs.txt` files in the current folder and its subfolders.

Usage:

```bash
abp clean-logs
```

### add-package

Adds an ABP package to a project by,

- Adding related nuget package as a dependency to the project.
- Adding `[DependsOn(...)]` attribute to the module class in the project (see the [module development document](../framework/architecture/modularity/basics.md)).

> Notice that the added module may require additional configuration which is generally indicated in the documentation of the related package.

Basic usage:

```bash
abp add-package <package-name> [options]
```

Examples:

```bash
abp add-package Volo.Abp.AspNetCore.Mvc.UI.Theme.Basic
```

- This example adds the `Volo.Abp.AspNetCore.Mvc.UI.Theme.Basic` package to the project.

#### Options

- `--project` or `-p`: Specifies the project (.csproj) file path. If not specified, CLI tries to find a .csproj file in the current directory.
- `--with-source-code`: Downloads the source code of the package to your solution folder and uses local project references instead of NuGet/NPM packages.
- `--add-to-solution-file`: Adds the downloaded package to your solution file, so you will also see the package when you open the solution on a IDE. (only available when `--with-source-code` is True)

> Currently only the source code of the basic theme packages([MVC](../framework/ui/mvc-razor-pages/basic-theme.md) and [Blazor](../framework/ui/blazor/basic-theme.md)) can be downloaded.
>
> - Volo.Abp.AspNetCore.Mvc.UI.Theme.Basic
> - Volo.Abp.AspNetCore.Components.WebAssembly.BasicTheme
> - Volo.Abp.AspNetCore.Components.Web.BasicTheme
> - Volo.Abp.AspNetCore.Components.Server.BasicTheme

### add-package-ref

Adds one or more package reference to target project, also adds ABP module dependency. Both reference and target projects must belong to same module.

```bash
abp add-package-ref <package-names> [options]
```

Examples:

```bash
abp add-package-ref Acme.BookStore.Domain
abp add-package-ref "Acme.BookStore.Domain Acme.BookStore.Domain.Shared" -t Acme.BookStore.Web
```

#### Options

- `--target-project` or `-t`: Name of the project that reference will be added. If not set, project in the current directory will be used.

### install-module

Installs a module, that is published as nuget packages, to a local module. Project relations are created according the types of the projects. For Examples: a `lib.domain-shared` project is added to `lib.domain-shared` project

```bash
abp install-module <module-name> [options]
```

Examples:

```bash
abp install-module Volo.Blogging

abp install-module Volo.Blogging -t "modules/crm/Acme.Crm.abpmdl"
```

#### Options

- `--target-module` or `-t`: Path (or folder path) of the target module that the other module will be installed to. If not set, the closest module to the current directory will be used.
- `--version` or `-v`: Nuget version of the module to be installed.

### install-local-module

Installs one module to another. Project relations are created according the types of the projects. For Examples: a `lib.domain-shared` project is added to `lib.domain-shared` project

```bash
abp install-local-module <module-path> [options]
```

Examples:

```bash
abp install-local-module Acme.OrderManagement

abp install-local-module Acme.OrderManagement -t "modules/crm/Acme.Crm.abpmdl"
```

#### Options

- `--target-module` or `-t`: Path (or folder path) of the target module that the other module will be installed to. If not set, the closest module to the current directory will be used.

### list-modules

Lists names of open-source application modules.

Usage:

```bash
abp list-modules [options]
```

Examples:

```bash
abp list-modules
```

### list-templates

Lists all available templates to create a solution.

Usage:

```bash
abp list-templates
```

### get-source

Downloads the source code of a module to your computer.

Usage:

```bash
abp get-source <module-name> [options]
```

Examples:

```bash
abp get-source Volo.Blogging

abp get-source Volo.Blogging --local-framework-ref --abp-path D:\GitHub\abp
```

#### Options

- `--output-folder` or `-o`: Specifies the directory that source code will be downloaded in. If not specified, current directory is used.
- `--version` or `-v`: Specifies the version of the  source code that will be downloaded. If not specified, latest version is used.
- `--preview`: If no version option is specified, this option specifies if latest [preview version](../release-info/previews.md) will be used instead of latest stable version.
- `--local-framework-ref --abp-path`: Path of [ABP GitHub repository](https://github.com/abpframework/abp) in your computer. This will be used for converting project references to your local system. If this is not specified, project references will be converted to NuGet references.

### add-source-code

Downloads the source code of a module and replaces package references with project references. This command only works if your ABP Commercial License has source-code access, or if source-code of the target module is free to all type of ABP Commercial Licenses.

```bash
abp add-source-code <module-name> [options]
```

Examples:

```bash
abp add-source-code Volo.Chat --add-to-solution-file
```

#### Options

- `--target-module` or `-t`: The module that will refer the downloaded source code. If not set, the module in the current directory will be used.
- `--add-to-solution-file`: Adds the downloaded source code to C# solution file and ABP Studio solution file.

### init-solution

Creates necessary files for a solution to be readable by ABP Studio. If the solution is generated via ABP Studio, you don't need this command. But it is not generated by ABP Studio, you need this command to make it work with ABP Studio.

```bash
abp init-solution [options]
```

Examples:

```bash
abp init-solution --name Acme.BookStore
```

#### Options

- `--name` or `-n`: Name for the solution. If not set,  it will be the same as the name of closest c# solution in the file system.

### kube-connect

Connects to Kubernetes cluster (*Available for* ***Business*** *or higher licenses*). Press `ctrl+c` to disconnect.

```bash
abp kube-connect [options]
```

Examples:

```bash
abp kube-connect

abp kube-connect -p Default.abpk8s.json

abp kube-connect -c docker-desktop -ns mycrm-local
```

#### Options

- `--profile` or `-p`: Kubernetes Profile path or name to be used. Path can be relative (to current directory) or full path, or you can simply give the name of profile if you run this command in same directory with the solution or profile. This parameter is not needed if you use `--namespace` and `--context` parameters.
- `--namespace` or `-ns`: The namespace that services running on.
- `--context` or `-c`: The context that services running in.
- `--wireguard-password` or `-wp`: Wireguard password for the profile. This is not needed if you already set it on the ABP Studio user interface.
- `--solution-path` or `-sp`: Path of the solution. If not set, the closest solution in file system will be used.

### kube-intercept

Intercepts a service running in Kubernetes environment (*Available for* ***Business*** *or higher licenses*). Press `ctrl+c` to stop interception.

```bash
abp kube-intercept <service-name> [options]
```

Examples:

```bash
abp kube-intercept mycrm-product-service -ns mycrm-local

abp kube-intercept mycrm-product-service -ns mycrm-local -a MyCrm.ProductService.HttpApi.Host.csproj

abp kube-intercept mycrm-product-service -ns mycrm-local -a MyCrm.ProductService.HttpApi.Host.csproj -pm 8080:80,8081:443
```

#### Options

- `--application` or `-a`: Relative or full path of the project that will intercept the service. If not set, the project in the current directory will be used.
- `--namespace` or `-ns`: The namespace that service running on.
- `--context` or `-sc`: The context that service running in. Default value is `docker-desktop`.
- `--port-mappings` or `-pm`: Port mappings for the service.

### list-module-sources

With this command, you can see the list of remote module sources that you can use to install modules. It is similar to the NuGet feed list in Visual Studio. 

```bash
abp list-module-sources
```

### add-module-source

Adds a remote module source to the list of sources that you can use to install modules. 

```bash
abp add-module-source [options]
```

You can create your own module source and add it to the list. It accepts a name and a url or a path as parameter. If you provide a path, it should be a local path that contains the modules json file. If you provide a url, it should be a url that contains the modules json file. The json file should be in the following format:

```json
{
	"name": "ABP Open Source Modules",
	"modules" : {
		"Volo.Abp.Account": {},
		"Volo.Abp.AuditLogging": {},
		"Volo.Abp.Identity": {},
    ...
	}
}
```

When you add a module source, you can install modules from that source using the `install-module` command. It attempts to find the package from NuGet, such as `Volo.Abp.Account.Installer`. You can configure a private NuGet feed and publish your modules to that feed. Each module has an installer package that is utilized to install the module into a solution. When you publish your module to a private feed, you should also publish the installer package to the same feed.

Examples:

```bash
abp add-module-source -n "Custom Source" -p "D:\packages\abp\modules.json"

abp add-module-source -n "Custom Http Source" -p "https://raw.githubusercontent.com/x/abp-module-store/main/abp-module-store.json"
```

#### Options

- `--name` or `-n`: The name of the module source.
- `--path` or `-p`: The path of the module source. It can be a local path or a url.

### delete-module-source

Deletes a remote module source from the list of sources that you can use to install modules. 

```bash
abp delete-module-source [options]
```

Examples:

```bash
abp delete-module-source -n "Custom Source"
```

#### Options

- `--name` or `-n`: The name of the module source.

### generate-proxy

Generates Angular, C# or JavaScript service proxies for your HTTP APIs to make easy to consume your services from the client side. Your host (server) application must be up and running before running this command.

Usage:

```bash
abp generate-proxy -t <client-type> [options]
```

Examples:

```bash
abp generate-proxy -t ng -url https://localhost:44302/
abp generate-proxy -t js -url https://localhost:44302/
abp generate-proxy -t csharp -url https://localhost:44302/
```

#### Options

- `--type` or `-t`: The name of client type. Available clients:
  - `csharp`: C#, work in the `*.HttpApi.Client` project directory. There are some additional options for this client:
    - `--without-contracts`: Avoid generating the application service interface, class, enum and dto types.
    - `--folder`: Folder name to place generated CSharp code in. Default value: `ClientProxies`.
   - `ng`: Angular. There are some additional options for this client:
     - `--api-name` or `-a`: The name of the API endpoint defined in the `/src/environments/environment.ts`. Default value: `default`.
     - `--source` or `-s`: Specifies the Angular project name to resolve the root namespace & API definition URL from. Default value: `defaultProject`.
     - `--target`: Specifies the Angular project name to place generated code in. Default value: `defaultProject`.
     - `--module`:  Backend module name. Default value: `app`.
     - `--entry-point`: Targets the Angular project to place the generated code.
     - `--url`: Specifies api definition url. Default value is API Name's url in environment file.
     - `--resource-api`: Generates the `GET` endpoints against the Resource API: they return an `rxResource`-based `ResourceRef` and take their parameters as a single `Signal` (a parameterless endpoint has no signal parameter and the optional `config` argument is unchanged), instead of returning an `Observable`. Off by default. This parameter requires Angular v22 or later.
     - `--prompt` or `-p`: Asks the options from the command line prompt (for the unspecified options).
  - `js`: JavaScript. work in the `*.Web` project directory. There are some additional options for this client:
    - `--output` or `-o`: JavaScript file path or folder to place generated code in.
- `--module` or `-m`: Specifies the name of the backend module you wish to generate proxies for. Default value: `app`.
- `--working-directory` or `-wd`: Execution directory. For `csharp` and `js` client types.
- `--url` or `-u`: API definition URL from.
- `--service-type` or `-st`: Specifies the service type to generate. `application`, `integration` and `all`, Default value: `all` for C#, `application` for JavaScript / Angular.

> See the [Angular Service Proxies document](../framework/ui/angular/service-proxies.md) for more.

### remove-proxy

Removes previously generated proxy code from the Angular, CSharp or JavaScript application. Your host (server) application must be up and running before running this command.

This can be especially useful when you generate proxies for multiple modules before and need to remove one of them later.

Usage:

```bash
abp remove-proxy -t <client-type> [options]
```

Examples:

```bash
abp remove-proxy -t ng
abp remove-proxy -t js -m identity -o Pages/Identity/client-proxies.js
abp remove-proxy -t csharp --folder MyProxies/InnerFolder
```

#### Options

- `--type` or `-t`: The name of client type. Available clients:
  - `csharp`: C#, work in the `*.HttpApi.Client` project directory. There are some additional options for this client:
    - `--folder`: Folder name to place generated CSharp code in. Default value: `ClientProxies`.
  - `ng`: Angular. There are some additional options for this client:
    - `--api-name` or `-a`: The name of the API endpoint defined in the `/src/environments/environment.ts`. Default value: `default`.
    - `--source` or `-s`: Specifies the Angular project name to resolve the root namespace & API definition URL from. Default value: `defaultProject`.
    - `--target`: Specifies the Angular project name to place generated code in. Default value: `defaultProject`.
    - `--url`: Specifies api definition url. Default value is API Name's url in environment file.
    - `--prompt` or `-p`: Asks the options from the command line prompt (for the unspecified options).
  - `js`: JavaScript. work in the `*.Web` project directory. There are some additional options for this client:
    - `--output` or `-o`: JavaScript file path or folder to place generated code in.
- `--module` or `-m`: Specifies the name of the backend module you wish to generate proxies for. Default value: `app`.
- `--working-directory` or `-wd`: Execution directory. For `csharp` and `js` client types.
- `--url` or `-u`: API definition URL from.

> See the [Angular Service Proxies document](../framework/ui/angular/service-proxies.md) for more.

### switch-to-preview

You can use this command to switch your solution or project to latest preview version of the ABP.

Usage:

```bash
abp switch-to-preview [options]
```

#### Options

- `--directory` or `-d`: Specifies the directory. The solution or project should be in that directory or in any of its sub directories. If not specified, default is the current directory.

### switch-to-nightly

You can use this command to switch your solution or project to latest [nightly](../release-info/nightly-builds.md) preview version of the ABP packages.

Usage:

```bash
abp switch-to-nightly [options]
```

#### Options

- `--directory` or `-d`: Specifies the directory. The solution or project should be in that directory or in any of its sub directories. If not specified, default is the current directory.

### switch-to-stable

If you're using the ABP preview packages (including nightly previews), you can switch back to latest stable version using this command.

Usage:

```bash
abp switch-to-stable [options]
```

#### Options

- `--directory` or `-d`: Specifies the directory. The solution or project should be in that directory or in any of its sub directories. If not specified, default is the current directory.

### switch-to-local

Changes all NuGet package references to local project references for all the .csproj files in the specified folder (and all its subfolders with any deep). It is not limited to ABP or Module packages.

Usage:

```bash
abp switch-to-local [options]
```

#### Options

- `--solution` or `-s`: Specifies the solution directory. The solution should be in that directory or in any of its sub directories. If not specified, default is the current directory.
- `--paths` or `-p`: Specifies the local paths that the projects are inside. You can use `|` character to separate the paths.

Examples:

```bash
abp switch-to-local --paths "D:\Github\abp|D:\Github\my-repo"
```

### upgrade

Upgrades the ABP modules to pro modules, such as upgrading [Identity](../modules/identity.md) to [Identity Pro](../modules/identity-pro.md). You can use this for [Single Layer Web Application](../solution-templates/single-layer-web-application/index.md) and [Layered Web Application](../solution-templates/layered-web-application/index.md) templates.
This command is specially designed for users who already started their development before having a license. Therefore this command requires license.

Usage:

```bash
abp upgrade [-t <template-name>] [options]
```

Examples:

```bash
abp upgrade -t app
abp upgrade -t app --language-management --gdpr --audit-logging-ui --text-template-management --openiddict-pro
abp upgrade -t app-nolayers --audit-logging-ui
abp upgrade -t app-nolayers -p D:\MyProjects\MyProject
```

#### Options

- `--path` or `-p`: Specifies the module path. The module should be in that directory. If not specified, the default is the current directory.
- `--gdpr`: Installs GDPR module too.
- `--language-management`: Installs Language Management module too.
- `--audit-logging-ui`: Installs Audit Logging Pro (UI) module too.
- `--text-template-management`: Installs Text Template Management module too.
- `--openiddict-pro`: Installs OpenIddict Pro (UI) module too.

### translate

Simplifies to translate [localization](../framework/fundamentals/localization.md) files when you have multiple JSON [localization](../framework/fundamentals/localization.md) files in a source control repository.

- This command will create a unified json file based on the reference culture. 
- It searches all the localization `JSON` files in the current directory and all subdirectories (recursively). Then creates a single file (named `abp-translation.json` by default) that includes all the entries need to be translated.
- Once you translate the entries in this file, you can then apply your changes to the original localization files using the `--apply` command.

> The main purpose of this command is to translate ABP localization files (since the [abp repository](https://github.com/abpframework/abp) has tens of localization files to be translated in different directories).

#### Creating the Translation File

First step is to create the unified translation file:

```bash
abp translate -c <culture> [options]
```

Examples:

```bash
abp translate -c de
```

This command created the unified translation file for the `de` (German) culture.

##### Additional Options

- `--reference-culture` or `-r`: Default `en`. Specifies the reference culture.
- `--output` or `-o`: Output file name. Default `abp-translation.json`.
- `--all-values` or `-all`: Include all keys to translate. By default, the unified translation file only includes the missing texts for the target culture. Specify this parameter if you may need to revise the values already translated before.

#### Applying Changes

Once you translate the entries in the unified translation file, you can apply your changes to the original localization files using the `--apply` parameter:

```bash
abp translate --apply  # apply all changes
abp translate -a       # shortcut for --apply
```

Then review changes on your source control system to be sure that it has changed the proper files and send a Pull Request if you've translated ABP resources. Thank you in advance for your contribution.

##### Additional Options

- `--file` or `-f`: Default: `abp-translation.json`. The translation file (use only if you've used the `--output` option before).

#### Online DeepL translate

The `translate` command also supports online translation. You need to provide your [DeepL Authentication Key](https://support.deepl.com/hc/en-us/articles/360020695820-Authentication-Key).

It will search all the `en.json(reference-culture)` files in the directory and sub-directory and then translate and generate the corresponding `zh-Hans.json(culture)` files.

```bash
abp translate -c zh-Hans --online --deepl-auth-key <auth-key>
```

### login

Some features of the CLI requires to be logged in to ABP Platform. The login command supports the following usage options:

```bash
abp login                                             # Opens a default browser to log in to ABP Platform via abp.io
abp login --device                                    # Use device login flow
abp login username -p ****** --password               # Use user password login
```

A new login with an already active session overwrites the previous session.

### login-info

Shows your login information such as **Name**, **Surname**, **Username**, **Email Address** and **Organization**.

```bash
abp login-info
```

### logout

Logs you out by removing the session token from your computer.

```bash
abp logout
```

### bundle

This command generates script and style references for ABP Blazor WebAssembly and MAUI Blazor project and updates the **index.html** file. It helps developers to manage dependencies required by ABP modules easily.  In order for `bundle` command to work, its **executing directory** or passed `--working-directory` parameter's directory must contain a Blazor or MAUI Blazor project file(*.csproj).

Usage:

```bash
abp bundle [options]
```

> This command is no longer needed if you are using Global Assets feature. See [Managing Global Scripts & Styles](../framework/ui/blazor/global-scripts-styles.md) for more information.

#### Options

- `--working-directory` or `-wd`: Specifies the working directory. This option is useful when executing directory doesn't contain a Blazor project file.
- `--force` or `-f`: Forces to build project before generating references.
- `--project-type` or `-t`: Specifies the project type. Default type is `webassembly`. Available types:
  - `webassembly`
  - `maui-blazor`
- `--version` or `-v`: Specifies the ABP Framework version that the project is using. This is helpful for those who use central package management.

`bundle` command reads the `appsettings.json` file inside the Blazor and MAUI Blazor project for bundling options. For more details about managing style and script references in Blazor or MAUI Blazor apps, see [Managing Global Scripts & Styles](../framework/ui/blazor/global-scripts-styles.md)

### install-libs

This command install NPM Packages for MVC / Razor Pages and Blazor Server UI types. Its **executing directory** or passed `--working-directory` parameter's directory must contain a project file(*.csproj).

`install-libs` command reads the `abp.resourcemapping.js` file to manage package. For more details see [Client Side Package Management](../framework/ui/mvc-razor-pages/client-side-package-management.md).

Usage:

```bash
abp install-libs [options]
```

#### Options

- `--working-directory` or `-wd`: Specifies the working directory. This option is useful when executing directory doesn't contain a project file.

### check-extensions

This command checks the installed ABP CLI extensions and updates them if necessary.

Usage:

```bash
abp check-extensions
```

### install-old-cli

This command installs the old ABP CLI with a specific version if it's specified. Otherwise, it installs the old ABP CLI with the latest stable version. Then, [you can directly use the old ABP CLI by simply passing the `--old` parameter at the end of the command or using the `abp-old` as the executing command](./differences-between-old-and-new-cli.md#using-the-old-abp-cli).

Usage:

```bash
abp install-old-cli [options]
```

### mcp-studio

Starts an MCP stdio bridge for AI tools (Cursor, Claude Desktop, VS Code, etc.) that connects to the local ABP Studio instance. ABP Studio must be running for this command to work.

> You do not need to run this command manually. It is invoked automatically by your AI tool once you add the MCP configuration to your IDE. See the [Configuration](../studio/model-context-protocol.md#configuration) examples.

> This command connects to the **local ABP Studio** instance. It is separate from the `abp mcp` command, which connects to the ABP.IO cloud MCP service and requires an active license.

Usage:

```bash
abp mcp-studio [options]
```

Options:

- `--endpoint` or `-e`: Overrides ABP Studio MCP endpoint. Default value is `http://localhost:38280/mcp/`.

Example:

```bash
abp mcp-studio
abp mcp-studio --endpoint http://localhost:38280/mcp/
```

For detailed configuration examples (Cursor, Claude Desktop, VS Code) and the full list of available MCP tools, see the [Model Context Protocol (MCP)](../studio/model-context-protocol.md) documentation.

> You can also run `abp help mcp-studio` to see available options and example IDE configuration snippets directly in your terminal.

### generate-razor-page

`generate-razor-page` command to generate a page class and then use it in the ASP NET Core pipeline to return an HTML page.

Usage:

1. Create a new `Razor Page(MyPage.cshtml)` that inherits from `AbpCompilationRazorPageBase` in `Views` folder.
2. Create a `MyPageModel` class in the same folder.
3. Create a `MyPage.js` and `MyPage.css` files in the same folder.
4. Add the following code to the `MyPage.cshtml`, `MyPage.css` and `MyPage.js` files.

```cs
public class MyPageModel
{
    public string Message { get; set; }

    public MyPageModel(string message)
    {
        Message = message;
    }
}
```

```cs
@using System.Globalization
@using Volo.Abp.AspNetCore.RazorViews
@inherits AbpCompilationRazorPageBase
@{
    Response.ContentType = "text/html; charset=utf-8";
    Response.StatusCode = 200;
}

@functions{
    public MyPage(MyPageModel model)
    {
        Model = model;
    }

    public MyPageModel Model { get; set; }
}

<html lang="@HtmlEncoder.Encode(CultureInfo.CurrentCulture.Name)">
    <head>
        <meta charset="utf-8" />
        <style>
            <%$ include: MyPage.css %>
        </style>
        <title>@HtmlEncoder.Encode(Model.Message)</title>
    </head>
    <body>
        <h3>@HtmlEncoder.Encode(Model.Message)</h3>

        <ul class="list-group">
            @for(int i = 0; i < 10; i++)
            {
                <li class="list-group-item">@i item</li>
            }
        </ul>

        <script>
            //<!--
            <%$ include: MyPage.js %>
            //-->
        </script>
    </body>
</html>
```

```css
body {
    background-color: #65b2ff;
    color: #495057;
    font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif;
}
```

```js
console.log('MyPage.js loaded!');
```

1. Finally, run the `generate-razor-page` command under the `Views` folder:

```bash
> abp generate-razor-page

Generating code files for pages in /MyProject/Views
  Generating code file for page MyPage.cshtml ...
    Inlining file MyPage.css
    Inlining file MyPage.js
    Done!
1 files successfully generated.
```

The output will be like in the above command output, and `MyPage.Designer.cs` file will be created in the same folder. It's a standard C# class that you can use it in the pipeline to return an HTML page:

```cs
app.Use(async (httpContext, next) =>
{
    if (true) // Your condition
    {
        var page = new MyPage(new MyPageModel("Test message"));
        await page.ExecuteAsync(httpContext);
    }
    else
    {
        await next();
    }
});
```

Razor Page

#### Options

- `--version` or `-v`: Specifies the version for ABP CLI to be installed.

### generate-jwks

Generates an RSA key pair for use with OpenIddict `private_key_jwt` client authentication.

The command produces two files:


| File                   | Description                                                                                                                                                    |
| ---------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `<prefix>.json`        | JWKS (JSON Web Key Set) containing the **public key**. Paste this into the **JSON Web Key Set** field of your OpenIddict application in the ABP management UI. |
| `<prefix>-private.pem` | PKCS#8 PEM **private key**. Store this securely in your client application and use it to sign JWT client assertions.                                           |


> **Security notice:** Never commit the private key file to source control. Add it to `.gitignore`. Only the JWKS (public key) needs to be shared with the authorization server.

Usage:

```bash
abp generate-jwks [options]
```

#### Options

- `--output` or `-o`: Output directory. Defaults to the current directory.
- `--key-size` or `-s`: RSA key size in bits. Supported values: `2048` (default), `4096`.
- `--alg`: Signing algorithm. Supported values: `RS256` (default), `RS384`, `RS512`, `PS256`, `PS384`, `PS512`.
- `--kid`: Custom Key ID. Auto-generated if not specified.
- `--file` or `-f`: Output file name prefix. Defaults to `jwks`. Generates `<prefix>.json` and `<prefix>-private.pem`.

#### Examples

```bash
# Generate with defaults (2048-bit RS256, current directory)
abp generate-jwks

# Generate with RS512 and 4096-bit key
abp generate-jwks --alg RS512 --key-size 4096

# Output to a specific directory with a custom file prefix
abp generate-jwks -o ./keys -f myapp
```

#### Workflow

1. Run `abp generate-jwks` to generate the key pair.
2. Open the ABP OpenIddict application management UI, select your **Confidential** application, choose **JWKS (private_key_jwt)** as the authentication method, and paste the contents of `jwks.json` into the **JSON Web Key Set** field.
3. In your client application, load the private key from the PEM file and sign JWT client assertions:

```csharp
// Load private key from PEM file
using var rsa = RSA.Create();
rsa.ImportFromPem(await File.ReadAllTextAsync("jwks-private.pem"));

// The kid must match the "kid" field in the JWKS registered on the server
var signingKey = new RsaSecurityKey(rsa) { KeyId = "<kid-from-jwks.json>" };
var signingCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256);

var now = DateTime.UtcNow;
var jwtHandler = new JsonWebTokenHandler();
var clientAssertion = jwtHandler.CreateToken(new SecurityTokenDescriptor
{
    // OpenIddict requires typ = "client-authentication+jwt"
    TokenType = "client-authentication+jwt",
    // iss and sub must both equal the client_id
    Issuer = "<your-client-id>",
    Audience = "<authorization-server-issuer-uri>",
    Subject = new ClaimsIdentity(new[]
    {
        new Claim(JwtRegisteredClaimNames.Sub, "<your-client-id>"),
        new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
    }),
    IssuedAt = now,
    NotBefore = now,
    Expires = now.AddMinutes(5),
    SigningCredentials = signingCredentials,
});

// Use the assertion in the token request
var tokenResponse = await httpClient.RequestClientCredentialsTokenAsync(
    new ClientCredentialsTokenRequest
    {
        Address = "<token-endpoint>",
        ClientId = "<your-client-id>",
        ClientCredentialStyle = ClientCredentialStyle.PostBody,
        ClientAssertion = new ClientAssertion
        {
            Type = OidcConstants.ClientAssertionTypes.JwtBearer,
            Value = clientAssertion,
        },
        Scope = "<requested-scopes>",
    });
```

### mcp

Runs a local [MCP (Model Context Protocol)](https://modelcontextprotocol.io/) bridge to the ABP.IO MCP service, so MCP clients such as Claude Code, Codex, Cursor and Visual Studio Code can search the ABP documentation, community articles, answered support questions and the framework source code.

The command communicates with the MCP client over `stdio` and forwards the tool calls to `https://mcp.abp.io` by default. It uses the credentials of the [logged in](../cli#login) user, so you should run `abp login` before using it and your organization must have an active license. An internet connection is also required: the command checks the server before starting and fails when it cannot be reached.

Usage:

```bash
abp mcp [get-config]
```

Examples:

```bash
abp mcp               # Starts the MCP server. MCP clients run this command themselves.
abp mcp get-config    # Prints the configuration to be added to your MCP client.
```

#### Configuring your MCP client

`abp mcp get-config` prints the following configuration:

```json
{
  "mcpServers": {
    "abp": {
      "command": "abp",
      "args": [
        "mcp"
      ],
      "env": {}
    }
  }
}
```

Claude Code uses that JSON directly. Add it to the `.mcp.json` file in your solution folder to enable the server for a single solution, or to `~/.claude.json` (`%USERPROFILE%\.claude.json` on Windows) to enable it for all of them. Cursor uses the same format in its own `mcp.json` file. For the other clients, check their documentation for the configuration file and the format they expect; the command and the arguments are always the same.

Codex uses the TOML format, so add the following section to `~/.codex/config.toml` (`%USERPROFILE%\.codex\config.toml` on Windows):

```toml
[mcp_servers.abp]
command = "abp"
args = ["mcp"]
```

#### Tools

| Tool | Description |
| --- | --- |
| `get_relevant_abp_documentation` | Searches the official ABP documentation. |
| `get_relevant_abp_articles` | Searches the ABP community articles. |
| `get_relevant_abp_support_questions` | Searches the previously answered support questions. |
| `search_source_code` | Searches the indexed ABP source code. |
| `list_abp_github_repositories` | Lists the ABP GitHub repositories available to the source code search. |

### test

Runs the AI-powered [UI/UX Test](../studio/ui-ux-test.md) or [Security Test](../studio/security-test.md) of a solution without the ABP Studio UI, or sets a GitHub repository up to run them on CI. The tests read the same inputs file as ABP Studio (`abp-ui-ux-test.json` or `abp-security.json` in the solution folder).

> This command needs the ABP Studio agent server: `dotnet tool install -g Volo.Abp.Studio.AgentServer`. The tests use AI, so sign in with `abp login` first (on CI, set `ABP_ACCESS_TOKEN`).

Usage:

```bash
abp test ui-ux [options]
abp test security [options]
abp test init-ci [options]
```

Options of `ui-ux` and `security`:

- `--solution` or `-s`: The `.abpsln` file. Default: the one in the current folder.
- `--mode`: `codebase` (reviews the code), `runtime` (tests the running applications) or `both`. Default: the inputs file's mode, else `both`.
- `--url`: The running applications to test, as `Name=<url>[,Name=<url>]`. Default: the `targets` of the inputs file.
- `--start`: Starts the solution's default run profile (containers, tasks, build and applications) before the test, and stops it afterwards.
- `--profile`: The run profile `--start` uses.
- `--changed-since`: Reviews only the code changed since a git ref (`origin/main`), a date (`2026-11-01`) or a time span (`7d`, `2w`).
- `--page`: Tests one page instead of the whole application, as `[Name=]<path>` (such as `Web=/Orders`) or a full address. Default: the inputs file's `page`.
- `--page-files`: With `--page`, the page's source files, comma-separated and relative to the solution folder. Default: found by the AI.
- `--model`: The model to test with.
- `--output`: The report folder. Default: `TestResults/ui-ux` or `TestResults/security`.
- `--fail-on`: Which findings fail the test. `ui-ux`: `defect` (default), `confirmed`, `high` or `none`. `security`: `high` (default), `any`, `confirmed` or `none`.
- `--verbose`: Writes detailed logs.

Options of `init-ci`:

- `--solution` or `-s`: The `.abpsln` file.
- `--repo` or `-r`: The GitHub repository (`owner/name`). Default: the repository of the solution folder.
- `--mode`: `both` (default) starts the applications and tests them with the code; `codebase` reviews the code only.
- `--force`: Replaces an existing workflow file.
- `--show-token`: Prints the CI token when the GitHub CLI (`gh`) is not installed, so you can add the secret yourself.

Exit codes of `ui-ux` and `security`: `0` passed, `1` findings past `--fail-on`, `2` error, `3` the test stopped before the end (the AI stopped it, or Ctrl+C), `4` the AI cannot be used.

Ctrl+C stops the test and writes the reports of what it found until then; a second Ctrl+C ends it at once, without reports.

Examples:

```bash
abp test ui-ux --mode both --start
abp test security --url Web=https://localhost:44302 --fail-on confirmed
abp test security --mode codebase --changed-since origin/main
abp test ui-ux --mode codebase --changed-since 7d
abp test security --url Web=https://localhost:44302 --page Web=/Orders
abp test init-ci
```

See [Running the AI Tests from the CLI and on CI](../studio/ai-testing-on-ci.md) for the details, the reports and the GitHub Actions workflow.

### modernize

Upgrades a solution to a newer ABP version, or switches its database provider, without the ABP Studio UI. It does the same as the [ABP Upgrade](../studio/abp-upgrade.md) and [Database Provider Switch](../studio/database-provider-switch.md) pages of ABP Studio.

> `run`, `assess` and `smoke` need the ABP Studio agent server: `dotnet tool install -g Volo.Abp.Studio.AgentServer`. `run` uses AI, and `assess` uses it to write the checks that are missing, so sign in with `abp login` first.

Usage:

```bash
abp modernize run [options]
abp modernize assess [options]
abp modernize verify [options]
abp modernize smoke [options]
```

- `run`: Does the whole change with the AI agent on a new Git branch, and checks the result. The solution must be in a Git repository without uncommitted changes, and its applications must be stopped.
- `assess`: Before the change, lists what it requires in the solution. It does not change the code.
- `verify`: After the change, lists what is still left. It does not use AI.
- `smoke`: Signs in and opens the solution's pages in a headless browser, before and after an ABP upgrade, and reports the pages that broke.

Common options:

- `--solution` or `-s`: The `.abpsln` file or the solution folder. Default: the current folder.
- `--change`: `abp-version` (default) or `db-provider`.
- `--to` or `-t`: The ABP version, or the database provider, to move to. Default for an ABP upgrade: the latest released version. Required for a database provider switch: `sqlserver`, `postgresql`, `mysql`, `mariadb`, `oracle`, `sqlite`, `mongodb`, `firebird`, `db2`, `informix`, `spanner`, `ydb`, or a Devart driver (`oracle-devart`, `postgresql-devart`, `mysql-devart`, `sqlite-devart`, `db2-devart`); a solution without ABP can also move to `cosmos`.
- `--from`: The version or the provider before the change. Default: the one the solution uses. `verify` takes `--from` and `--to` from the last `assess` or `run`.
- `--output` or `-o`: The report folder. Default: `TestResults/abp-upgrade` or `TestResults/db-switch`.
- `--model`: The AI model to work with (`run` and `assess`).

Options of `run`:

- `--start`: Starts the applications to compare the pages and the API before and after the change.
- `--rounds`: The maximum number of rounds. Default: `10`.
- `--agent-timeout`: The maximum minutes of one agent session. Default: `90`.
- `--resume`: Goes on with a run that was stopped or cut off.
- `--allow-remote-database`: Runs although the development settings point to a database that is not on this machine. The run changes that database.
- `--init-git`: Creates a Git repository for a solution that is not in one, without asking.
- `--no-runtime-install`: Does not install a missing .NET runtime.
- `--license-key`: Asks for the license key of a Devart driver without showing it. You can set the `Devart__LicenseKey` environment variable instead. Do not write the key in the command.

Options of `assess`, `verify` and `smoke`:

- `--fail-on`: What fails the command: `open` (default), `any` or `none`.
- `--no-ai`: Only for `assess`: does not write the checks of the documents that have none yet.
- `--start`: Only for `smoke`: starts the applications first. Otherwise they must be running.
- `--phase`: Only for `smoke`: `before` or `after` the upgrade. Default: found from the solution's version.
- `--base-url`: Only for `smoke`: the addresses of the applications, as `Name=url[,Name=url]`.
- `--headed`: Only for `smoke`: shows the browser.

Exit codes: `0` nothing left (for `run`: the solution is healthy), `1` items or problems left, `2` error.

Examples:

```bash
abp modernize run --to 11.0.1 --start
abp modernize run --resume
abp modernize assess --to 11.0.1
abp modernize verify --fail-on any
abp modernize run --change db-provider --to postgresql --start
```

## See Also

- [Examples for the new command](./new-command-samples.md)
- [Video tutorial](https://abp.io/video-courses/essentials/abp-cli)
