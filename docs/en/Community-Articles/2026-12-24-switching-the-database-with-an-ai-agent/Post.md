Changing the database of an ABP solution looks like a small job. You replace a package, change `UseSqlServer()` to `UseNpgsql()`, create the migrations again and update the connection strings. ABP documents these steps.

Then the application starts, and the differences appear. A search that found "Acme" finds nothing for "acme". A unique index rejects rows the old database accepted. Nothing in the code says so, because the code did not change. The database did.

**Database Provider Switch** is a new page in ABP Studio that does this work with an AI agent. It makes the changes on a branch of its own, and compares the application before and after.

This article introduces the tool, and then tells what we learned while we moved the same applications from one database to another, again and again.

## What Database Provider Switch does

You select a target, and the agent moves the solution to it: the packages and module dependencies, the `Use...()` calls, the connection strings, the migrations, the Docker Compose and Helm files, and the code that depends on the old database.

![The Database Provider Switch page in ABP Studio](database-provider-switch.png)

An ABP solution can move between:

- **Relational databases**: SQL Server, PostgreSQL, MySQL, MariaDB, Oracle, SQLite, Firebird, Db2, Informix, Google Cloud Spanner and YDB. The page lists the ones that have a package for your Entity Framework Core version.
- **Entity Framework Core and MongoDB**, in both directions. This replaces the whole data layer: the repositories, the configuration and the test setup.
- **Drivers of the same database**, such as from Npgsql to Devart dotConnect. The database and its data stay as they are.

It also works on .NET solutions that use Entity Framework Core without ABP.

> The switch changes the **code** and sets up a new development database with the seed data. It does not move the data of your existing environments. Plan that as a separate step before you deploy.

## How an automatic run works

```mermaid
flowchart TD
    A[Read the new provider's documentation and write the checks] --> B[Build, test and open the application on the old database]
    B --> C[The agent makes the changes on a new branch]
    C --> D[Create the new database, then build, test, open and compare again]
    D -->|Something broke or is left| C
    D -->|Nothing is left| E[Report]
```

It is the same engine as [ABP Upgrade](https://abp.io/community/articles/upgrading-abp-solutions-with-an-ai-agent-what-we-learned-cdo2ob8c), so a run follows the same steps. Before the change, Studio builds the projects, runs the tests, signs in, opens the pages and calls the `GET` endpoints of the API. After it, Studio does the same on the new database. Whatever broke goes back to the agent in the next round.

There is one difference in the comparison. The new database has new data, so a list that is empty after the switch does not count as broken.

![A Database Provider Switch run in progress](database-provider-switch-run.png)

In this run, a book store application moved from SQL Server to PostgreSQL in 15 minutes and one round. All 10 projects built, the tests gave the same results as before, and no page or API endpoint that worked on SQL Server broke on PostgreSQL.

![The result of the run: the project now uses PostgreSQL](database-provider-switch-result.png)

The work is on its own Git branch, one commit per round, and the report says what was done with each item of the documentation.

## What we learned

### 1. The same model behaves differently

Take a query like this:

```csharp
var customer = await _customerRepository.FirstOrDefaultAsync(x => x.Name == "acme");
```

With the default settings, SQL Server ignores case and finds "Acme". PostgreSQL does not. The code compiles on both, and a test that writes "acme" and reads "acme" passes on both.

There are more of these: how a database stores times, whether a unique index lets rows with `NULL` repeat, whether an empty string becomes `NULL`, how long a text column or an index name can be. So the agent gets a list of the places where databases differ, and checks each one for your entities and for the modules you use.

### 2. MongoDB does not track your changes

With Entity Framework Core, this code is enough to save the change:

```csharp
var order = await _orderRepository.GetAsync(id);
order.AddNote(text);
```

The `DbContext` tracks the order and writes it when the unit of work completes. MongoDB has no change tracking, so the last line is missing:

```csharp
await _orderRepository.UpdateAsync(order);
```

In our run an existing test caught this, and the agent added the line. If your solution may use both one day, call `UpdateAsync` everywhere. It works on both.

### 3. "The migration succeeded" is not a result

In a switch to MariaDB, the first try used a provider that does not support it. The migration command reported success, and the database had no tables.

Messages like this are easy to believe, for people and for agents. That is why a successful command does not finish a run. The switch counts as done only when the seed data is there, a user can sign in, and the pages open.

### 4. Everything can be green for the wrong reason

SQLite allows one writer at a time. After a switch to it, the sign-in waited for itself: the request had an open transaction, and the security log was written in another one.

The agent found the reason and a fast solution: it turned off the default transactions of the web application. The build, the tests and the pages were all fine. But if a request failed halfway, its first changes would now stay in the database.

No comparison shows this, because it only appears when something fails. We noticed it in the agent's own summary. Now the agent is not allowed to turn transactions off. If it finds no other way, it leaves the item to you and says why.

### 5. The computer is part of the switch

A new database needs a server, so the agent starts one in a container. Two things went wrong there at first:

- **The port was taken.** Another PostgreSQL was already using 5432. The agent must not stop a program it did not start, so it now gives the new database another port.
- **The version came from habit.** The agent chose the PostgreSQL version it knew best, not the current one. Now Studio chooses it: the version your solution already uses, or the newest stable one, pinned in your files.

When the run ends, it stops the containers it started and keeps their data. The report gives the command that starts them again.

## What it does not do

- **It does not move your data.** Users, tenants, settings and your own records in the existing environments need a migration of their own.
- **It does not measure performance.** The same query can be fast on one database and slow on another. Test your important queries with realistic data.
- **It does not judge how pages look.** It compares data, errors and API results.
- **It does not replace a review.** Read the branch before you merge it. A switch between Entity Framework Core and MongoDB needs more attention than one between two relational databases.

## Try it

1. Update ABP Studio to the latest version and open your solution. Commit your work and stop the running applications.
2. Click **Tools** > **Database Provider Switch** and select the target.
3. Choose **Automatic** and click **Run Automatically**.

To see the list of changes first, choose **Manual** and click **Find What to Change**. It does not edit your code.

The same switch also runs from the [command line](https://abp.io/docs/latest/cli). It needs the ABP Studio agent server, and you have to be signed in:

```bash
# Once: install the agent server and sign in
dotnet tool install -g Volo.Abp.Studio.AgentServer
abp login

# List what a switch would change
abp modernize assess --change db-provider --to postgresql

# Do the switch and compare the pages
abp modernize run --change db-provider --to postgresql --start
```

## If you switch by hand

These habits help without our tool too:

- Search your code for raw SQL, column types and SQL defaults before you start.
- Test a search with different upper and lower case.
- Look at every unique index that has a nullable column.
- Run the data seed twice, starting from an empty database. The second run has to pass too.
- Make a request fail halfway, and check that nothing was saved.
- Plan how the existing data moves before you change the code, not after.

We would like to hear which databases you move between, and what surprised you there.

## Further reading

- [Database Provider Switch](https://abp.io/docs/latest/studio/database-provider-switch)
- [Switch to Another DBMS for Entity Framework Core](https://abp.io/docs/latest/framework/data/entity-framework-core/other-dbms)
- [MongoDB Integration](https://abp.io/docs/latest/framework/data/mongodb)
- [Upgrading ABP Solutions with an AI Agent](https://abp.io/community/articles/upgrading-abp-solutions-with-an-ai-agent-what-we-learned-cdo2ob8c)
