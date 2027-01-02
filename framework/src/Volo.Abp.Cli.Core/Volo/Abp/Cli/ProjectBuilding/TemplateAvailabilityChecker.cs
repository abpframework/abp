using System;
using System.Linq;
using NuGet.Versioning;
using Volo.Abp.Cli.Args;
using Volo.Abp.Cli.Commands;
using Volo.Abp.Cli.ProjectBuilding.Templates.App;
using Volo.Abp.Cli.ProjectBuilding.Templates.MvcModule;

namespace Volo.Abp.Cli.ProjectBuilding;

/// <summary>
/// Stops the commands that ask for a template that isn't published for the requested ABP version.
/// </summary>
public static class TemplateAvailabilityChecker
{
    private const int FirstMajorVersionWithoutTemplates = 12;

    private static readonly string[] RemovedTemplates =
    {
        AppTemplate.TemplateName,
        AppNoLayersTemplate.TemplateName,
        ModuleTemplate.TemplateName
    };

    public static void Check(string template, string projectName, CommandLineArgs commandLineArgs)
    {
        // The template comes from the user's own folder or address
        if (commandLineArgs.Options.GetOrNull(NewCommand.Options.TemplateSource.Short, NewCommand.Options.TemplateSource.Long) != null)
        {
            return;
        }

        var version = commandLineArgs.Options.GetOrNull(NewCommand.Options.Version.Short, NewCommand.Options.Version.Long);

        if (IsAvailable(template, version, typeof(TemplateAvailabilityChecker).Assembly.GetName().Version.Major))
        {
            return;
        }

        var newCommand = template == ModuleTemplate.TemplateName
            ? $"abp new-module {projectName}"
            : $"abp new {projectName} -t app-react";

        throw new CliUsageException(
            $"The '{template}' template is not available for ABP {FirstMajorVersionWithoutTemplates}.0 and later versions. " +
            $"Use this ABP Studio CLI command instead: {newCommand}" + Environment.NewLine +
            $"To use the '{template}' template, specify an older version with the --{NewCommand.Options.Version.Long} option.");
    }

    public static bool IsAvailable(string template, string version, int cliMajorVersion)
    {
        if (!RemovedTemplates.Contains(template, StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }

        // The latest version is used when no version is specified
        var majorVersion = SemanticVersion.TryParse(version ?? string.Empty, out var semanticVersion)
            ? semanticVersion.Major
            : cliMajorVersion;

        return majorVersion < FirstMajorVersionWithoutTemplates;
    }
}
