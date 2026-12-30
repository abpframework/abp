On December 8, Microsoft patched a critical flaw in ASP.NET on .NET Framework, now known as NemesIIS. The researcher who found it [worked with the help of AI models](https://www.slcyber.io/research/nemesiis). The first attacks were seen [the next day](https://www.aikido.dev/blog/nemesiis), and within a week Microsoft was describing [a worm that spreads through it](https://www.microsoft.com/en-us/security/blog/2026/12/11/critical-asp-net-iis-vulnerabilities-exploitation-mitigation-microsoft-defender-guidance/).

AI now helps the people who search for vulnerabilities, on both sides. So it makes sense to point it at your own application first.

**Security Test** is a page in ABP Studio that does this. It reviews your code, attacks your running application the way a penetration tester would, and then tries to prove its own findings wrong.

This article introduces the tool, and then tells what we learned when we ran it on a large application of our own: [abp.io](https://abp.io).

> We do not describe the individual findings from abp.io here. The code samples are invented for this article. What we want to share is what we learned, because that part is useful for any application.

## What Security Test does

![The Security Test page in ABP Studio, with two confirmed findings from a small demo application](security-test.png)

It has two parts, and you can run one or both:

- **Codebase**: AI reads the source code and looks for problems such as missing authorization, injection, insecure configuration and hardcoded secrets.
- **Runtime**: an AI agent attacks the running application. It opens the pages in a browser, finds the API endpoints and sends real requests, as a visitor and as a signed-in user.

**It is not only for ABP solutions.** You can test any ASP.NET Core application with it. When the solution uses ABP, the review also knows the framework. It does not report what ABP already protects for you, and it checks that your own code makes full use of features such as permissions and tenant isolation.

The two parts see different things. Take this application service:

```csharp
[Authorize]
public class OrderAppService : ApplicationService, IOrderAppService
{
    public async Task<OrderDto> GetAsync(Guid id)
    {
        var order = await _orderRepository.GetAsync(id);
        return ObjectMapper.Map<Order, OrderDto>(order);
    }
}
```

It compiles, it has an `[Authorize]` attribute, and its tests pass. But any signed-in user who has the id of an order can read it, whoever the order belongs to. A plain controller or a minimal API endpoint can have the same mistake. The code review can suspect this. With two test accounts, the runtime part can show it: it signs in as one user and asks for the other user's order.

This kind of mistake is common. *Broken Access Control* is still number one in the [OWASP Top 10:2025](https://owasp.org/Top10/2025/0x00_2025-Introduction/).

## How a test runs

1. **It attacks the application.** The agent signs in with the test account you give it, crawls the pages, checks the API endpoints and follows whatever looks weak.
2. **It reviews the code**, a few files at a time. Every group of files is reviewed twice, because one pass misses things that another one finds.
3. **It verifies.** A separate agent takes each finding and tries to reproduce it. What it proves false is removed. The rest is marked **Confirmed** or **Unconfirmed**.
4. **You decide.** Each finding comes with its severity, the attack path and a suggested fix. You can send the ones you choose to the ABP Studio AI Agent, and re-verify them after the change.

We built it on applications with planted vulnerabilities, and with traps: code that looks dangerous and is safe. We also had to remove every hint from their comments and documents. The AI reads those too.

Then we tried it on something real.

## What we learned on abp.io

abp.io is not a demo. It is several applications that have grown for years, with many people working on them. These are the lessons we would take to any other project.

### 1. Group by cause before you fix

A report from a large application is long, but many of its items are the same problem in different words, or one missing rule that shows up in several places. Grouped by cause, the list gets much shorter.

Then put it in order. The severity label is one part of that. The other part is who can reach the problem: a stranger, a signed-in user, or only an administrator.

### 2. Fix one problem at a time

An AI agent can fix the whole list in one go. The result is a change that nobody can review: which line closes which problem, and what else is different now for normal users?

Small steps are faster in the end. Reproduce the problem, write a test that fails because of it, make the smallest change that closes it, and commit it on its own.

### 3. "Confirmed" is a strong hint, not a verdict

The labels tell you where to start. They do not replace trying it yourself. A confirmed finding can be right about the code while nothing outside the application reaches that code. An unconfirmed one can be real, because the test could not build the situation it needed.

If you cannot reproduce a problem, do not "fix" it yet. And if something is meant to be that way, such as a page that is public on purpose, add it to the `abp-security.json` file with the reason. The next test will not report it again.

### 4. The obvious fix can close the wrong door

For an endpoint without a permission, an agent likes to suggest the strongest solution: close it. Sometimes that is right. If nobody uses an endpoint any more, delete it. Deleted code needs no protection.

In other places a real screen depends on the endpoint, and the correct fix is a permission check. Which permission? That is a question about your business, not about your code. The AI can list who calls a method. It cannot know who *should*.

The same goes for limits and filters. Before you restrict what users can send, look at what they already sent. Old content has to keep working.

### 5. Look for the second way in

A rule is added to one method, and another method returns the same data without it. The finding is closed, its test passes, and the data is still open.

When you fix an access rule, search for **every** way to that data, not only for the one in the report. It also helps to let somebody else try to break your fix. The person who wrote it tests the attack they had in mind.

### 6. Move secrets out of the code, in the right order

Passwords and API keys find their way into `appsettings.json` and into constants in the code, usually because it was the quickest way to make something work. We used this project to move ours to environment variables. ABP and ASP.NET Core read them without extra code:

```bash
# appsettings.json: "WeatherService": { "ApiKey": "..." }
export WeatherService__ApiKey=...
```

The change is small. The order is what matters:

1. **Move the value without changing it.** The application reads the same value from a new place, so nothing should behave differently. If something does, you know why.
2. **Set it in every environment, then delete it from the repository.** The other way round, the next deployment finds the missing one for you.
3. **Then replace the value.** Deleting a secret from a file does not delete it from the Git history. Only a new value makes the old one worthless.

Two details are easy to miss:

- **Decide what happens when the value is missing.** The application should stop with a clear error, or refuse the request. A check that compares an empty key with an empty key lets everybody in.
- **Developers need the values too.** An environment variable on your computer is visible to every application on it, and a common name such as `ConnectionStrings__Default` can change the settings of another project. For local development, [user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) belong to one project and stay outside the repository.

### 7. A short list can be bad news

If the test cannot sign in, it sees only what a visitor sees. The list of findings is short then, and looks like good news.

**Runtime Test Statistics** shows what a run covered: the pages, the endpoints, and the account it was signed in with. Read it before you read the findings.

![Runtime Test Statistics of a small demo application: tested without an account, two pages, three endpoints](security-test-statistics.png)

## Finding is getting cheap. Fixing is not.

AI made it fast to find problems. Fixing them still takes a person's time and judgment, and that is why most of the lessons above are about fixing. What others reported this year shows the same gap:

- By December 5, Anthropic had reported 5,279 vulnerabilities found with AI to open-source projects. To its knowledge, [1,424 were patched](https://red.anthropic.com/2026/cvd/).
- In the first half of 2026, half of the exploited vulnerabilities were attacked within [80 days of publication](https://www.vulncheck.com/blog/state-of-exploitation-1h-2026), down from 120 days in 2025. Almost a quarter were attacked on the day of publication or before it.
- The same report counts 1,061 vulnerabilities discovered with AI, and 14 of them were exploited. A long list is not a list of emergencies. You still have to choose.
- In [a study by Snyk](https://snyk.io/blog/vulnbump), which sells its own fixing agent, a coding agent working alone failed 124 of 307 dependency upgrades. In 70 of those, it said that it had fixed vulnerabilities that were still there.

The last one is why Security Test does not take the word of the agent that made the change. A finding shows as fixed only after it is verified again.

## Two things to check today

Security Test looks at *your* code. It does not look for known vulnerabilities in the framework or in your packages. Two from this year concern .NET developers directly:

- **NemesIIS (CVE-2026-142748)** affects ASP.NET on .NET Framework 3.5 and 4.x. [ASP.NET Core is not affected](https://www.aikido.dev/blog/nemesiis). If you still have an older application on IIS, install the December updates and restart the whole server. Restarting IIS [is not enough](https://www.microsoft.com/en-us/security/blog/2026/12/11/critical-asp-net-iis-vulnerabilities-exploitation-mitigation-microsoft-defender-guidance/).
- **CVE-2026-40372** affects version 10.0.0 to 10.0.6 of the `Microsoft.AspNetCore.DataProtection` package, mainly on Linux and macOS. Version 10.0.7 fixes it. If your application was affected and open to the internet, [Microsoft also recommends](https://github.com/dotnet/announcements/issues/395) rotating the Data Protection keys. The update rejects forged tokens, but tokens that your application signed for an attacker in the meantime stay valid until you do. API keys and refresh tokens issued in that period have to be replaced separately.

For the packages in your solution, this command is a good start:

```bash
dotnet list package --vulnerable --include-transitive
```

## What it does not do

- **It does not prove that your application is secure.** It finds problems. An empty list means that this run found none.
- **It does not know your business rules.** Write the important ones into the test instructions, such as "a teacher sees only the students of their own class".
- **It is not for production.** It sends real requests, and they can change or delete data. Use a development or test environment whose data you can lose.
- **It does not replace a review or a professional penetration test.** It lets them start from a better place.

## Try it

1. Update ABP Studio to the latest version, open your solution and start your applications in the Solution Runner. If your solution does not use ABP, open it the first time with **File > Initialize Existing Solution** and pick its `.sln` or `.slnx` file.
2. Click **Security Test** in the menu bar and choose **Codebase + Runtime**.
3. Tick your applications under **Apps to Test**, and add two test accounts in **Configure Inputs**.
4. Click **Start Test** and choose **Test the whole application**.

A large application takes time. For a first look, choose **Test a page…** instead and test the page you have just built.

The same test runs from the command line and in your CI pipeline. It needs the ABP Studio agent server, and you have to be signed in. To test with your accounts, click **Save to File** in **Configure Inputs** first, and set the environment variables that the file names for the passwords:

```bash
# Once: install the agent server and sign in
dotnet tool install -g Volo.Abp.Studio.AgentServer
abp login

# Test the code and the running applications
abp test security --mode both --start

# In a pull request: review only the changed code
abp test security --mode codebase --changed-since origin/main
```

## If you have a long list from any tool

These habits help without our tool too:

- Merge duplicates and group by cause before you fix anything.
- Reproduce first. Then write the test, then the fix.
- One problem, one commit.
- Try every fix twice: as the attacker, and as the user who is allowed.
- Look for the second way to the same data.
- Let somebody else try to break your fix.
- When you find a secret in the code, move it out, and then replace it with a new one.
- Keep the report private until the fixes are live. It is a map of your application.

We would like to hear how it goes with your application. Please tell us about the process, and keep the findings to yourself.

## Further reading

- [Security Test](https://abp.io/docs/latest/studio/security-test)
- [AI Testing in ABP Studio](https://abp.io/docs/latest/studio/ai-testing)
- [Running the AI Tests from the CLI and on CI](https://abp.io/docs/latest/studio/ai-testing-on-ci)
- [Authorization in ABP](https://abp.io/docs/latest/framework/fundamentals/authorization)
- [Upgrading ABP Solutions with an AI Agent](https://abp.io/community/articles/upgrading-abp-solutions-with-an-ai-agent-what-we-learned-cdo2ob8c)
