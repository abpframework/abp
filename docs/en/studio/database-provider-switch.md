```json
//[doc-seo]
{
    "Description": "Move a solution to another database provider with ABP Studio, such as from SQL Server to PostgreSQL or from Entity Framework Core to MongoDB, with the AI agent making the changes and Studio checking the result."
}
```

# ABP Studio: Database Provider Switch

````json
//[doc-nav]
{
  "Previous": {
    "Name": "ABP Upgrade",
    "Path": "studio/abp-upgrade"
  },
  "Next": {
    "Name": "Concepts",
    "Path": "studio/concepts"
  }
}
````

*Database Provider Switch* moves the open solution to another database provider, such as from SQL Server to PostgreSQL, or from Entity Framework Core to MongoDB. The [AI Agent](ai-agent.md) makes the changes, and ABP Studio checks that the solution still builds, passes its tests and works as before.

It works the same way as [ABP Upgrade](abp-upgrade.md): the same *Automatic* and *Manual* ways, requirements, sign-in account, results and *Resume Run*. This page explains only what is different.

> The switch changes the **code** and sets up a new development database with the seed data. It does not move the data of your existing environments. Before you deploy the switch, move what they hold (users, tenants, settings and your own records) to the new database separately. The confirmation of an automatic run and the report (under **Good to know**) remind you of this.

## Starting a Switch

1. Click *Tools* > *Database Provider Switch*. *Current* shows the provider the solution uses.
2. Select the provider to move to in *Target*.
3. Choose one of the ways:
   - *Automatic*: click *Run Automatically*. The run works on a new branch, such as `db-switch/sqlserver-to-postgresql`.
   - *Manual*: create a new Git branch yourself, click *Find What to Change*, then *Start the Switch*, and *Check Again* when the work is done.

![database-provider-switch](images/modernize/database-provider-switch.png)

The pages and the API are compared with before the switch only in *Automatic*. The new database has new data, so a list that is empty after the switch does not count as broken.

## What Changes

The list shows where each of these applies in the solution:

- The provider's package, its module dependency and the `Use...()` calls.
- Connection strings.
- The migrations, which are created again for the new provider.
- Provider-specific configuration, column types, SQL defaults and raw SQL.
- Containers and health checks. Studio picks a fixed, stable version of the database's container image.

Some differences between databases need a decision, such as text comparisons that become case-sensitive on PostgreSQL. The agent keeps the current behavior where it can, and the report lists what it decided.

### To or from MongoDB

Entity Framework Core and MongoDB need different data layers, so this switch replaces the whole project: its repositories, its configuration and its test setup. Review such a switch more carefully than one between two relational databases.

## Supported Providers

For ABP solutions, *Target* can list:

| Provider | Notes |
| --- | --- |
| SQL Server, PostgreSQL, MySQL, Oracle, SQLite | With ABP's own integration packages. |
| MongoDB | With ABP's MongoDB integration. |
| MariaDB | ABP's [Pomelo package](../framework/data/entity-framework-core/mysql.md#use-pomelo-provider) supports MariaDB, but Pomelo has no release for EF Core 10 and later yet. The switch uses `Microting.EntityFrameworkCore.MySql`, a community fork of Pomelo, directly. ABP's modules are not tested with it: test the result well. |
| Firebird, Db2, Informix, Google Cloud Spanner, YDB | ABP has no integration package for them, so the provider's own package is used. ABP's modules are not tested on them: test the result well. |
| Oracle, PostgreSQL, MySQL, SQLite and Db2 with Devart dotConnect | Paid drivers; see below. |

The list shows only the providers that have a package for the Entity Framework Core version of the solution. If a provider is missing, its package may not support that version yet.

### Paid Devart drivers

A Devart driver needs your Devart license key. When you select one, a *License key* box appears next to *Target*. The key is not saved: enter it again for each run. While the run works, the solution and the agent receive it as the `Devart__LicenseKey` environment variable, and it is masked in the logs.

Moving between a database's own driver and its Devart driver keeps the database, its data and its migrations.

## Solutions without ABP

*Database Provider Switch* also works on .NET solutions that use Entity Framework Core without ABP, including Azure Cosmos DB as a target. A solution that uses the MongoDB .NET driver directly can move to Entity Framework Core.

These solutions have no standard sign-in page, so the agent records how to sign in and which pages to open before the switch. *Configure Inputs* is not shown for them.

## Before You Run the Solution

If the agent started the new database in a container during an automatic run, the run stops that container when it ends; its data stays. *Summary* and the run's logs give the `docker start` command. Run it before you open the applications.

## Using the CLI

````bash
abp modernize run --change db-provider --to postgresql --start
````

To only see what a switch would change, and to check it afterwards:

````bash
abp modernize assess --change db-provider --to postgresql
abp modernize verify --change db-provider
````

See the [`modernize` command](../cli/index.md#modernize) for the provider names and all options. The reports are written to `TestResults/db-switch` in the solution folder.

## See Also

- [ABP Upgrade](abp-upgrade.md)
- [Switch to Another DBMS for Entity Framework Core](../framework/data/entity-framework-core/other-dbms.md)
- [MongoDB Integration](../framework/data/mongodb)
- [AI Agent](ai-agent.md)
