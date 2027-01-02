using Shouldly;
using Volo.Abp.Cli.Args;
using Volo.Abp.Cli.ProjectBuilding;
using Xunit;

namespace Volo.Abp.Cli;

public class TemplateAvailabilityChecker_Tests
{
    [Theory]
    [InlineData("app", "12.0.0", 11, false)]
    [InlineData("app-nolayers", "12.0.0-rc.1", 11, false)]
    [InlineData("module", "13.1.0", 11, false)]
    [InlineData("app", null, 12, false)]
    [InlineData("app", null, 11, true)]
    [InlineData("app", "11.4.0", 12, true)]
    [InlineData("module", "9.0.0", 12, true)]
    [InlineData("app-pro", "12.0.0", 12, true)]
    [InlineData("module-pro", null, 12, true)]
    [InlineData("console", null, 12, true)]
    [InlineData("wpf", "12.0.0", 12, true)]
    public void Should_Find_The_Available_Templates(string template, string version, int cliMajorVersion, bool expected)
    {
        TemplateAvailabilityChecker.IsAvailable(template, version, cliMajorVersion).ShouldBe(expected);
    }

    [Theory]
    [InlineData("app", "abp new Acme.BookStore -t app-react")]
    [InlineData("module", "abp new-module Acme.BookStore")]
    public void Should_Show_The_Command_To_Use_When_A_Template_Is_Not_Available(string template, string command)
    {
        var args = new CommandLineArgs("new", "Acme.BookStore");
        args.Options["version"] = "12.0.0";

        Should.Throw<CliUsageException>(() => TemplateAvailabilityChecker.Check(template, "Acme.BookStore", args))
            .Message.ShouldContain(command);
    }

    [Fact]
    public void Should_Allow_A_Custom_Template_Source()
    {
        var args = new CommandLineArgs("new", "Acme.BookStore");
        args.Options["version"] = "12.0.0";
        args.Options["template-source"] = "my-templates";

        Should.NotThrow(() => TemplateAvailabilityChecker.Check("app", "Acme.BookStore", args));
    }
}
