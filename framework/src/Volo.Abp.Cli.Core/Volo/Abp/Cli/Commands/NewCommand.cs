using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using Volo.Abp.Cli.Args;
using Volo.Abp.Cli.Bundling;
using Volo.Abp.Cli.Commands.Services;
using Volo.Abp.Cli.LIbs;
using Volo.Abp.Cli.ProjectBuilding;
using Volo.Abp.Cli.ProjectBuilding.Events;
using Volo.Abp.Cli.ProjectBuilding.Templates.Module;
using Volo.Abp.Cli.ProjectModification;
using Volo.Abp.Cli.Utils;
using Volo.Abp.Cli.Version;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Local;
using Volo.Abp.Internal.Telemetry;
using Volo.Abp.Internal.Telemetry.Constants;
using Volo.Abp.Internal.Telemetry.Constants.Enums;

namespace Volo.Abp.Cli.Commands;

public class NewCommand : ProjectCreationCommandBase, IConsoleCommand, ITransientDependency
{
    public const string Name = "new";

    protected TemplateProjectBuilder TemplateProjectBuilder { get; }
    public ITemplateInfoProvider TemplateInfoProvider { get; }

    private readonly ITelemetryService _telemetryService;

    public NewCommand(
        ConnectionStringProvider connectionStringProvider,
        SolutionPackageVersionFinder solutionPackageVersionFinder,
        ICmdHelper cmdHelper,
        IInstallLibsService installLibsService,
        CliService cliService,
        AngularPwaSupportAdder angularPwaSupportAdder,
        InitialMigrationCreator initialMigrationCreator,
        ThemePackageAdder themePackageAdder,
        ILocalEventBus eventBus,
        IBundlingService bundlingService,
        ITemplateInfoProvider templateInfoProvider,
        TemplateProjectBuilder templateProjectBuilder,
        AngularThemeConfigurer angularThemeConfigurer,
        CliVersionService cliVersionService, 
        ITelemetryService telemetryService) :
        base(connectionStringProvider,
            solutionPackageVersionFinder,
            cmdHelper,
            installLibsService,
            cliService,
            angularPwaSupportAdder,
            initialMigrationCreator,
            themePackageAdder,
            eventBus,
            bundlingService,
            angularThemeConfigurer,
            cliVersionService)
    {
        TemplateInfoProvider = templateInfoProvider;
        TemplateProjectBuilder = templateProjectBuilder;
        _telemetryService = telemetryService;
    }

    public async Task ExecuteAsync(CommandLineArgs commandLineArgs)
    {
        var projectName = NamespaceHelper.NormalizeNamespace(commandLineArgs.Target);
        if (string.IsNullOrWhiteSpace(projectName))
        {
            throw new CliUsageException("Project name is missing!" + Environment.NewLine + Environment.NewLine + GetUsageInfo());
        }

        ProjectNameValidator.Validate(projectName);

        Logger.LogInformation("Creating your project...");
        Logger.LogInformation("Project name: " + projectName);

        var template = commandLineArgs.Options.GetOrNull(Options.Template.Short, Options.Template.Long);
        if (template != null)
        {
            Logger.LogInformation("Template: " + template);
        }
        else
        {
            template = (await TemplateInfoProvider.GetDefaultAsync()).Name;
        }

        TemplateAvailabilityChecker.Check(template, projectName, commandLineArgs);

        var isTiered = commandLineArgs.Options.ContainsKey(Options.Tiered.Long);
        if (isTiered)
        {
            Logger.LogInformation("Tiered: yes");
        }

        var projectArgs = await GetProjectBuildArgsAsync(commandLineArgs, template, projectName);

        await CheckCreatingRequirements(projectArgs);

        var result = await TemplateProjectBuilder.BuildAsync(
            projectArgs
        );
        
        var activityName = ActivityNameConsts.AbpCliCommandsNewSolution;

        if (ModuleTemplateBase.IsModuleTemplate(template))
        {
            activityName = ActivityNameConsts.AbpCliCommandsNewModule;
        }
        
        await _telemetryService.AddActivityAsync(activityName, o =>
        {
            o[ActivityPropertyNames.CreationTool] = AbpTool.OldCli;
            o[ActivityPropertyNames.Template] = template;
        });

        ExtractProjectZip(result, projectArgs.OutputFolder);

        Logger.LogInformation($"'{projectName}' has been successfully created to '{projectArgs.OutputFolder}'");

        await CheckCreatedRequirements(projectArgs);

        await CreateOpenIddictPfxFilesAsync(projectArgs);
        await RunGraphBuildForMicroserviceServiceTemplate(projectArgs);
        await CreateInitialMigrationsAsync(projectArgs);

        await ConfigureAngularAfterMicroserviceServiceCreatedAsync(projectArgs, template);

        var skipInstallLibs = commandLineArgs.Options.ContainsKey(Options.SkipInstallingLibs.Long) || commandLineArgs.Options.ContainsKey(Options.SkipInstallingLibs.Short);
        if (!skipInstallLibs)
        {
            await RunInstallLibsForWebTemplateAsync(projectArgs);
            ConfigureAngularJsonForThemeSelection(projectArgs);
        }

        var skipBundling = commandLineArgs.Options.ContainsKey(Options.SkipBundling.Long) || commandLineArgs.Options.ContainsKey(Options.SkipBundling.Short);
        if (!skipBundling)
        {
            await RunBundleInternalAsync(projectArgs);
        }

        await ConfigurePwaSupportForAngular(projectArgs);

        if (!commandLineArgs.Options.ContainsKey(Options.NoOpenWebPage.Long))
        {
            OpenRelatedWebPage(projectArgs, template, isTiered, commandLineArgs);
        }
    }

    private Task CheckCreatingRequirements(ProjectBuildArgs projectArgs)
    {
        return Task.CompletedTask;
    }

    private async Task CheckCreatedRequirements(ProjectBuildArgs projectArgs)
    {
        var requirementWarningMessages = new List<string>();

        if (projectArgs.ExtraProperties.ContainsKey("PreRequirements:Redis"))
        {
            var isConnected = false;
            try
            {
                var redis = await ConnectionMultiplexer.ConnectAsync("127.0.0.1", options => options.ConnectTimeout = 3000);
                isConnected = redis.IsConnected;
            }
            catch (Exception)
            {
                // ignored
            }
            finally
            {
                if (!isConnected)
                {
                    requirementWarningMessages.Add("\t* Redis is not installed or not running on your computer.");
                }
            }
        }

        if (requirementWarningMessages.Any())
        {
            requirementWarningMessages.AddFirst("NOTICE: The following tools are required to run your solution:");

            await EventBus.PublishAsync(new ProjectPostRequirementsCheckedEvent
            {
                Message = requirementWarningMessages.JoinAsString(Environment.NewLine)
            }, false);

            foreach (var error in requirementWarningMessages)
            {
                Logger.LogWarning(error);
            }
        }
    }

    public string GetUsageInfo()
    {
        var sb = new StringBuilder();

        sb.AppendLine("");
        sb.AppendLine("Usage:");
        sb.AppendLine("");
        sb.AppendLine("  abp new <project-name> [options]");
        sb.AppendLine("");
        sb.AppendLine("Options:");
        sb.AppendLine("");
        sb.AppendLine("-t|--template <template-name>               (default: app)");
        sb.AppendLine("-u|--ui <ui-framework>                      (if supported by the template)");
        sb.AppendLine("-m|--mobile <mobile-framework>              (if supported by the template)");
        sb.AppendLine("-d|--database-provider <database-provider>  (if supported by the template)");
        sb.AppendLine("-o|--output-folder <output-folder>          (default: current folder)");
        sb.AppendLine("-v|--version <version>                      (default: latest version)");
        sb.AppendLine("--preview                                   (Use latest pre-release version if there is at least one pre-release after latest stable version)");
        sb.AppendLine("-ts|--template-source <template-source>     (your local or network abp template source)");
        sb.AppendLine("-csf|--create-solution-folder               (default: true)");
        sb.AppendLine("-cs|--connection-string <connection-string> (your database connection string)");
        sb.AppendLine("--dbms <database-management-system>         (your database management system)");
        sb.AppendLine("--theme <theme-name>                        (if supported by the template. default: leptonx-lite)");
        sb.AppendLine("--tiered                                    (if supported by the template)");
        sb.AppendLine("--no-ui                                     (if supported by the template)");
        sb.AppendLine("--no-random-port                            (Use template's default ports)");
        sb.AppendLine("--separate-auth-server                      (if supported by the template)");
        sb.AppendLine("--local-framework-ref --abp-path <your-local-abp-repo-path>  (keeps local references to projects instead of replacing with NuGet package references)");
        sb.AppendLine("-sib|--skip-installing-libs                      (Doesn't run `abp install-libs` command after project creation)");
        sb.AppendLine("-sb|--skip-bundling                             (Doesn't run `abp bundle` command after Blazor Wasm project creation)");
        sb.AppendLine("-sc|--skip-cache                                (Always download the latest from our server and refresh their templates folder cache)");
        sb.AppendLine("");
        sb.AppendLine("Examples:");
        sb.AppendLine("");
        sb.AppendLine("  abp new Acme.BookStore");
        sb.AppendLine("  abp new Acme.BookStore --tiered");
        sb.AppendLine("  abp new Acme.BookStore -u angular");
        sb.AppendLine("  abp new Acme.BookStore -u angular -d mongodb");
        sb.AppendLine("  abp new Acme.BookStore -m none");
        sb.AppendLine("  abp new Acme.BookStore -m react-native");
        sb.AppendLine("  abp new Acme.BookStore -m maui");
        sb.AppendLine("  abp new Acme.BookStore -d mongodb");
        sb.AppendLine("  abp new Acme.BookStore -d mongodb -o d:\\my-project");
        sb.AppendLine("  abp new Acme.BookStore -t module");
        sb.AppendLine("  abp new Acme.BookStore -t module --no-ui");
        sb.AppendLine("  abp new Acme.BookStore -t console");
        sb.AppendLine("  abp new Acme.BookStore -ts \"D:\\localTemplate\\abp\"");
        sb.AppendLine("  abp new Acme.BookStore -csf false");
        sb.AppendLine("  abp new Acme.BookStore --local-framework-ref --abp-path \"D:\\github\\abp\"");
        sb.AppendLine("  abp new Acme.BookStore --dbms mysql");
        sb.AppendLine("  abp new Acme.BookStore --theme basic");
        sb.AppendLine("  abp new Acme.BookStore --connection-string \"Server=myServerName\\myInstanceName;Database=myDatabase;User Id=myUsername;Password=myPassword\"");
        sb.AppendLine("");
        sb.AppendLine("See the documentation for more info: https://abp.io/docs/latest/cli");

        return sb.ToString();
    }

    public static string GetShortDescription()
    {
        return "Generate a new solution based on the ABP startup templates.";
    }
}
