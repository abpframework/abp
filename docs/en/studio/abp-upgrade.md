```json
//[doc-seo]
{
    "Description": "Upgrade a solution to a newer ABP version with ABP Studio: find what the migration guides change in your code, let the AI agent make the changes on a branch of its own, and check that the solution still works as before."
}
```

# ABP Studio: ABP Upgrade

````json
//[doc-nav]
{
  "Previous": {
    "Name": "Running the AI Tests from the CLI and on CI",
    "Path": "studio/ai-testing-on-ci"
  },
  "Next": {
    "Name": "Database Provider Switch",
    "Path": "studio/database-provider-switch"
  }
}
````

*ABP Upgrade* moves the open solution to a newer ABP version. It reads the [migration guides](../release-info/migration-guides) between the two versions, finds which of their changes apply to your code, lets the [AI Agent](ai-agent.md) make them, and checks that the solution still builds, passes its tests and works as before.

Updating the package versions alone is what `abp update` does; see [Upgrading ABP Based Solutions](../release-info/upgrading.md). ABP Upgrade also handles what the guides ask for: changed APIs, database migrations, settings, and the libraries ABP moved to, such as from AutoMapper to Mapperly.

## Automatic and Manual

| | Automatic | Manual |
| --- | --- | --- |
| Who works | The agent does the whole upgrade without asking you | You go through it with the agent in the chat, or make the changes yourself |
| Git | Works on a new branch and commits each round | Works on the branch you are on and commits nothing |
| Checks | Build, tests, migration guides, solution checks, pages and API, after every round | Migration guides, solution checks, pages and API, when you click *Check Again* |
| A solution that does not run | The agent prepares it first (client libraries, certificates, database) | Studio tells you why it does not open |

## Requirements

- An open ABP solution.
- A working AI connection: an ABP AI plan, or your own model configured in *AI Settings* (see [AI Agent Configuration](ai-agent-configuration.md)). An upgrade makes many AI calls; with an ABP AI plan, they use its credits.
- For *Automatic*: the solution in a Git repository without uncommitted changes, and its applications stopped. If the solution is not in a repository, Studio offers to create one.
- Applications that start and let you sign in. Otherwise the pages cannot be compared.

> The upgrade uses your **development database**: it applies the new migrations, seeds data and can create test users. If the development settings point to a database that is not on your computer, the automatic run names it and asks before it starts. Do not point them to a database you cannot lose.

## Upgrading Automatically

1. Click *ABP Upgrade* in the menu bar. *Current* shows the version the solution is on.
2. Select the version to move to in *Target*.
3. Choose *Automatic* and, optionally, pick a model in *AI model*.
4. Click *Run Automatically*. Studio names the branch it will work on, such as `abp-upgrade/9.3.6-to-11.0.1`. Click *Start the Run*.

![abp-upgrade](images/modernize/abp-upgrade.png)

The run then works on its own:

1. It reads the migration guides and writes the checks for this upgrade.
2. It builds the solution, runs its tests, opens its pages and calls its API, to know how it behaves **before** the upgrade.
3. The agent updates the packages and handles the changes that apply to the solution.
4. It builds, tests, opens and checks everything again. What broke goes back to the agent in the next round.

The run ends when nothing is left, when two rounds in a row make no progress, or after ten rounds. It takes 10 minutes to an hour, depending on the size of the solution.

> The agent does not ask for permission during an automatic run: it edits files and runs commands (builds, tests, containers and the solution's applications).

If the projects target an old .NET version whose runtime is not installed, the confirmation says so, and Studio can install that runtime from Microsoft on Windows. Choose *Start Without Installing* to go on without it.

### Following and stopping the run

*Logs* lists the stages of the run with their durations; click a stage to see its steps. The upgrade goes on while you work in another tab, but keep the solution open: closing it, or opening another one, stops the run.

![abp-upgrade-run](images/modernize/abp-upgrade-run.png)

*Stop* asks what happens to the work so far:

- **Keep the Work** commits it on the run's branch.
- **Undo Everything** deletes the branch and its changes, and returns to the branch you were on.
- **Continue the Run** goes on.

A run whose work was kept, or that was cut off when Studio closed, can go on later with *Resume Run*. *Discard* forgets the unfinished run; its branch stays.

### After the run

The top of the page says how the upgrade went. Review the branch and its results, then merge it as you merge any other branch.

## Upgrading Manually

1. Commit your work and **create a new Git branch**; *Manual* does not create one.
2. Choose *Manual*, select the *Target* and click *Find What to Change*. The page lists the changes that apply to the solution, with the files and lines. Nothing is changed yet.
3. Click *Start the Upgrade* to hand the list to the agent in the chat, or make the changes yourself.
4. When the work is done, click *Check Again*:
   - *Check* lists what is left, without using AI.
   - *Check and Fix* also hands what is left to the agent.

![abp-upgrade-manual](images/modernize/abp-upgrade-manual.png)

With *Compare Pages* on, *Find What to Change* also opens the pages, and *Check Again* compares them. If the application does not open at the first step, run the `DbMigrator` project, make sure you can sign in, and click *Find What to Change* again: without the pages as they are now, nothing can be compared later.

## Signing In to the Application

To compare the pages, Studio signs in to the application as the `admin` user, with the password in the solution's own settings. If that password was changed in the application, or another user should be used, click *Configure Inputs* and enter the account before you start.

The account is kept on your computer only, **unencrypted**, in `.abpstudio/ui-test-secrets.json` in the solution folder. Studio keeps this file out of Git; do not share it. Clear the fields to go back to the solution's own account.

## Results

After the upgrade, *Problems* lists only what needs you. The most important ones come first: failed checks, projects that do not build, failing tests, and pages or API endpoints that broke. When nothing is left, the page says that the project is upgraded.

- Tick the items and click *Fix Selected* to send them to the agent, or fix them yourself. Then click *Check Again*.
- After an automatic run, *Check Again* > *Check and Fix* goes on with the run: the agent works on what is left, in rounds, on the same branch.
- In *Manual*, *Mark as Done* closes an item that needs no change.

*View Results* (after an automatic run, *View* > *Results*) opens the full report. For each change in the migration guides, it says what was done, what the agent decided and why, and what did not apply to your solution. Two sections deserve attention before you deploy:

- **Breaking changes to know**: what is different now for your users, for other applications or for the deployment. For example, users have to sign in again after a move from IdentityServer to OpenIddict.
- **Good to know**: information that needs no change in the code, such as the license of a library.

After an automatic run, *View* > *Logs* opens the record of the run: what the agent did in each round, and the changes made only so that the solution runs on your computer, such as ports. Those changes are in commits of their own; revert the ones you do not need.

### What is compared

- **Pages**: each list page is opened, and its rows, its console errors and its API requests are compared with before the upgrade.
- **API**: the `GET` endpoints in the application's OpenAPI document are called and their results compared. Endpoints whose names suggest an action, such as export or delete, are left out.

The comparison does not tell whether a page still *looks* the same. Open the important pages yourself, or run the [UI/UX Test](ui-ux-test.md).

### Checks of the solution

Studio also looks for shortcuts an upgrade should not take. For example, it reports removed or skipped tests, changed old migrations, a new migration that drops tables with their data, and model changes without a migration.

## Decisions the Agent Makes

- When a guide offers a choice, the agent keeps the application behaving as it did, unless the new behavior fixes a security problem. The report lists these decisions.
- When ABP moved to another library and documents the move, the solution moves too.
- A new theme or UI component library, such as LeptonX or MudBlazor, is only mentioned. It would change every page, so the choice is yours.
- *Automatic* also upgrades the ABP modules added to the solution with their source code, and keeps your own edits in them. If you and ABP changed the same lines, the agent merges them; the run's logs show each file. In *Manual*, *Check Again* reports the modules that are still on the old version.

## The Checks Folder

The checks are written by AI from the ABP documentation and kept in `etc/abp-studio/modernize-rules` in the solution. Commit this folder: later checks, your teammates and CI then use the same checks, without AI.

Since AI writes them, a check can be wrong. When the agent's work is right and its check is not, the item can stay in the list although the solution works; the agent's note on the item says why.

## Using the CLI

The same upgrade runs without the ABP Studio UI:

````bash
abp modernize run --to 11.0.1 --start
````

`--start` starts the applications to compare the pages. To only see what an upgrade would change, and to check it afterwards:

````bash
abp modernize assess --to 11.0.1
abp modernize verify
````

See the [`modernize` command](../cli/index.md#modernize) for all options. The reports are written to `TestResults/abp-upgrade` in the solution folder, also as JSON and SARIF for CI.

## Troubleshooting

- **The application shows `Invalid object name` or a similar missing table error.** The new migrations were not applied to the database. Run the `DbMigrator` project and read its output.
- **The sign-in worked before the upgrade and fails now.** Look at the application's `Logs/logs.txt`. If the password was changed in the application, enter the account in *Configure Inputs*. Otherwise check the new migration: a column it adds can hold a wrong default value for the users that already exist.
- **The pages were not compared.** The application did not open before the upgrade, or the sign-in failed. The report says why.
- **The *Target* list does not have the version I want.** It lists the released versions newer than the solution's version, with the latest patch of each.
- **A migration guide has no checks.** The AI could not be used, or the guide could not be read. The report names the guide; follow it yourself. When the AI could not write the check of a single item, the agent reads that item in the guide and records what it did, as with the other items.
- **The buttons are disabled and the page says that the other page is working.** *ABP Upgrade* and *Database Provider Switch* change the same files, so one waits for the other.

## See Also

- [Database Provider Switch](database-provider-switch.md)
- [Migration Guides](../release-info/migration-guides)
- [Upgrading ABP Based Solutions](../release-info/upgrading.md)
- [AI Agent](ai-agent.md)
