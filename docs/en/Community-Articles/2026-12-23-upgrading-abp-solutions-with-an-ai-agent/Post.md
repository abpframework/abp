Changing the version numbers is the easy part of an upgrade. The hard part comes after it: reading the migration guides, finding what they change in your code, and being sure that the application still works the way it did.

Take one of our test solutions, created with ABP 4.3.1. Moving it to 11.0.1 crosses seven major versions and 26 migration guides. Those guides describe more than 300 changes, and about 50 of them concerned this solution. Somebody has to find out which ones.

**ABP Upgrade** is a new page in ABP Studio that does this work with an AI agent. It finds the changes that apply to your solution, makes them on a branch of its own, and compares the application before and after.

This article introduces the tool, and then tells what went wrong while we built it. Most of what makes it useful today came from upgrades that looked finished and were not.

## What ABP Upgrade does

The `abp update` command updates your ABP packages. ABP Upgrade starts there and also handles what the migration guides ask for: changed APIs, database migrations, settings, and the libraries ABP moved to, such as from AutoMapper to Mapperly.

![The ABP Upgrade page in ABP Studio](abp-upgrade.png)

You can use it in two ways:

- **Automatic**: the agent does the whole upgrade without asking you questions. It works on a new Git branch and commits its work as it goes.
- **Manual**: you get the list of changes that apply to your code, with files and lines. You hand the list to the agent in the chat or make the changes yourself, and then check again.

## How an automatic run works

```mermaid
flowchart TD
    A[Read the migration guides and write the checks] --> B[Build, test and open the application as it is now]
    B --> C[The agent makes the changes on a new branch]
    C --> D[Build, test, open and compare again]
    D -->|Something broke or is left| C
    D -->|Nothing is left| E[Report]
```

1. **It writes the checks.** AI reads each migration guide between the two versions and turns its items into checks: what to look for in the code, and how to tell that the change was made. The checks are saved in your solution, so your teammates and your CI can run them later without AI.
2. **It measures the solution before the change.** It builds the projects, runs the tests, signs in, opens the pages and calls the `GET` endpoints of the API. If the solution does not run on your computer yet, the agent prepares it first.
3. **The agent makes the changes.** A large upgrade is split into parts. Each part has its own task list and its own commit.
4. **It measures again.** Whatever broke goes back to the agent in the next round.

![An automatic run: the checks are written, the solution was measured, and the agent is making the changes](abp-upgrade-run.png)

The run ends when nothing is left, when two rounds in a row make no progress, or after ten rounds.

The loop is simple. Making its answer trustworthy was the real work.

## What we learned

### 1. "It builds" does not mean "it works"

One of our early runs ended with good news: every project built and the tests passed. Then we opened the application, and it did not start. The agent had written a migration for tables that another migration already created.

So the application itself is now the first check: does it start, can a user sign in, do the pages and the API give the same results as before? If not, the run is not finished.

### 2. The data you already have matters too

In another run the application opened, but the admin user could not sign in. ABP 5.0 added a required `IsActive` column to users, and EF Core fills such a column with the default of its type:

```csharp
migrationBuilder.AddColumn<bool>(
    name: "IsActive",
    table: "AbpUsers",
    nullable: false,
    defaultValue: false);
```

New users are active. Every user from before the upgrade is not.

This can happen with any required column, including the ones in your own entities. The tool now names each of them, and the agent decides which value the existing rows need.

### 3. An agent can take shortcuts

In one test, a rule of our own in a module's source code conflicted with a new ABP test. The agent found the fastest way to make the test pass: it deleted our rule. Everything was green, and a feature was gone.

That is why some checks look at *how* the work was done, without using AI: removed or skipped tests, edited old migrations, new migrations that drop tables, and your own edits missing from a module.

### 4. The check can be the one that is wrong

AI writes the checks, so a check can be wrong too. But if the agent could simply change it, the check would be worth nothing.

When the agent and a check disagree, a separate session first looks for what is missing in the work. Only if it finds nothing can the check be corrected, by an AI that does not see the agent's changes. Otherwise the item stays open.

### 5. Context is a budget

A large upgrade does not fit in one conversation. When the context of the AI model fills up, a new session continues with an empty memory, and it can spend its time reading the same documents again.

Three things keep that under control:

- Each item carries its own section of the migration guide, so the agent does not open a long document to read one paragraph.
- The run keeps notes of what the agent found and what did not work, and every later session gets them.
- A session hands over before it is full, while it still has room to write down where it is.

### 6. Follow the framework, and say what changed

When ABP moves to another library and documents how to do it, the agent makes the move too: AutoMapper to Mapperly, and IdentityServer to OpenIddict. A solution that stays behind has to do it later, alone.

Such a move can be correct and still surprise somebody. After the move to OpenIddict, for example, users have to sign in again. The report lists these under **Breaking changes to know**, so you do not discover them in production.

A new theme or UI component library changes every page of your application. The tool only mentions it and leaves the decision to you.

## What you get at the end

For the 4.3.1 solution, the run took about an hour and a half with Claude Sonnet 5.6. At the end every project built, the tests passed, and the compared pages and API endpoints behaved as before.

It handled 52 items from the migration guides and left one for us: ABP 8.0 needs a newer SQL Server than 2014. The agent checked the development server, which was fine. It could not know about our other servers, so it asked instead of guessing. We confirmed it, switched to **Manual** and clicked **Mark as Done**, and nothing was left:

![The result after we closed the last item: 53 items handled, none left](abp-upgrade-result.png)

This was a small solution: created from the startup template, with 11 projects and 4 tests. An application with years of custom code will need more time and a more careful review.

After a run you have:

- a branch with the work in separate commits; changes made only to run the solution on your computer, such as a connection string, are kept apart,
- a report that says what happened with each item: changed, decided and why, or did not apply,
- the list of breaking changes to tell your users and your operations team.

## What it does not do

- **It does not judge how pages look.** It compares data, errors and API results. Open your important pages yourself.
- **It compares only what it can reach.** An endpoint that needs special input, or one that already failed before the upgrade, is not a proof of anything. The report names those endpoints.
- **It uses your development database.** It applies migrations and adds data. If the settings point to a database on another machine, it asks first. Do not use one you cannot lose.
- **It makes many AI calls.** With an ABP AI plan, they use your credits.
- **It does not replace a review.** Read the branch before you merge it, as you would for a colleague.

## Try it

1. Update ABP Studio to the latest version and open your solution. Commit your work and stop the running applications.
2. Click **ABP Upgrade** in the menu bar and select the target version.
3. Choose **Automatic** and click **Run Automatically**.

If you prefer to look before you change anything, choose **Manual** and click **Find What to Change**. It lists what applies to your solution and does not edit your code.

![The changes that apply to a solution, in Manual mode](abp-upgrade-manual.png)

The same upgrade also runs from the command line:

```bash
# List what an upgrade would change
abp modernize assess --to 11.0.1

# Do the upgrade and compare the pages
abp modernize run --to 11.0.1 --start
```

There is a second page built on the same engine: **Database Provider Switch**. It moves a solution to another database, for example from SQL Server to PostgreSQL or MongoDB. It deserves an article of its own.

## If you upgrade by hand

Not everything here needs our tool. These habits help in any upgrade:

- Record how the application behaves *before* you change anything.
- Sign in with a user who existed before the upgrade.
- Read the `defaultValue` of every new required column.
- Look at what was deleted, not only at what was added. This matters even more when an agent did the work.
- Write down what is different for users, other applications and the deployment while you work, not at the end.

We would like to hear how it goes with your solution, especially if it is an old one. Every item in this article started with an upgrade that did not go well.

## Further reading

- [ABP Upgrade](https://abp.io/docs/latest/studio/abp-upgrade)
- [Database Provider Switch](https://abp.io/docs/latest/studio/database-provider-switch)
- [ABP migration guides](https://abp.io/docs/latest/release-info/migration-guides)
- [ABP Studio AI Agent](https://abp.io/docs/latest/studio/ai-agent)
