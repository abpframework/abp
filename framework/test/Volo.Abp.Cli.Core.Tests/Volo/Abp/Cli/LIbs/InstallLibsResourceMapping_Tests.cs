using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Newtonsoft.Json;
using NSubstitute;
using Shouldly;
using Volo.Abp.Cli.Utils;
using Xunit;

namespace Volo.Abp.Cli.LIbs;

public class InstallLibsResourceMapping_Tests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "abp-install-libs-tests", Guid.NewGuid().ToString("N"));
    private readonly InstallLibsService _service;
    private readonly ICmdHelper _cmd = Substitute.For<ICmdHelper>();
    private string Project => Path.Combine(_directory, "Web");
    private string Package => Path.Combine(Project, "node_modules", "theme");
    private string Libs => Path.Combine(Project, "wwwroot", "libs");

    public InstallLibsResourceMapping_Tests()
    {
        Directory.CreateDirectory(Package);
        Directory.CreateDirectory(Libs);
        File.WriteAllText(Path.Combine(Project, "Web.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk.Web\" />");
        File.WriteAllText(Path.Combine(Project, "package.json"), "{}");
        File.WriteAllText(Path.Combine(Project, "appsettings.json"), "private configuration");
        File.WriteAllText(Path.Combine(_directory, "secret.txt"), "outside the project");
        File.WriteAllText(Path.Combine(Package, "theme.css"), "body {}");
        File.WriteAllText(Path.Combine(Libs, "old.css"), "old");
        _cmd.RunCmdAndGetOutput("npm -v").Returns("10.9.0");
        _cmd.RunCmdAndGetOutput("yarn -v", Arg.Any<string>()).Returns("1.22.22");
        _service = new InstallLibsService(new NpmHelper(_cmd)) { Logger = NullLogger<InstallLibsService>.Instance };
    }

    public void Dispose()
    {
        Directory.Delete(_directory, true);
    }

    [Fact]
    public async Task Should_Copy_Package_Resources_And_Clean_Libs()
    {
        WritePackageMapping(new[] { "@libs" }, ("@node_modules/theme/*.css", "@libs/theme"));

        await _service.InstallLibsAsync(Project);

        File.ReadAllText(Path.Combine(Libs, "theme", "theme.css")).ShouldBe("body {}");
        File.Exists(Path.Combine(Libs, "old.css")).ShouldBeFalse();
    }

    [Fact]
    public async Task Package_Should_Not_Clean_Files_Outside_Libs()
    {
        WritePackageMapping(new[] { "./appsettings.json", "../secret.txt" });

        await _service.InstallLibsAsync(Project);

        File.Exists(Path.Combine(Project, "appsettings.json")).ShouldBeTrue();
        File.Exists(Path.Combine(_directory, "secret.txt")).ShouldBeTrue();
    }

    [Theory]
    [InlineData("../secret.txt", "@libs/theme")]
    [InlineData("./appsettings.json", "@libs/theme")]
    [InlineData("@node_modules/theme/*.css", "@libs/../../Outside")]
    public async Task Package_Should_Not_Copy_Outside_The_Project_Resources(string source, string destination)
    {
        WritePackageMapping(Array.Empty<string>(), (source, destination));

        await _service.InstallLibsAsync(Project);

        Directory.GetFiles(_directory, "secret.txt", SearchOption.AllDirectories).Length.ShouldBe(1);
        Directory.GetFiles(_directory, "appsettings.json", SearchOption.AllDirectories).Length.ShouldBe(1);
        Directory.Exists(Path.Combine(Project, "Outside")).ShouldBeFalse();
        Directory.Exists(Path.Combine(_directory, "Outside")).ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Copy_Project_Resources_From_The_Project_Mapping()
    {
        Directory.CreateDirectory(Path.Combine(Project, "assets"));
        File.WriteAllText(Path.Combine(Project, "assets", "local.css"), "local");
        File.WriteAllText(Path.Combine(Project, "abp.resourcemapping.js"),
            "module.exports = { mappings: { \"./assets/local.css\": \"@libs/local\" } };");

        await _service.InstallLibsAsync(Project);

        File.ReadAllText(Path.Combine(Libs, "local", "local.css")).ShouldBe("local");
    }

    [Fact]
    public async Task Project_Exclusions_Should_Keep_Files_From_Package_Clean_Rules()
    {
        File.WriteAllText(Path.Combine(Libs, "keep.txt"), "keep");
        File.WriteAllText(Path.Combine(Project, "abp.resourcemapping.js"), "module.exports = { clean: [ \"!@libs/**/keep.txt\" ] };");
        WritePackageMapping(new[] { "@libs" });

        await _service.InstallLibsAsync(Project);

        File.Exists(Path.Combine(Libs, "keep.txt")).ShouldBeTrue();
        File.Exists(Path.Combine(Libs, "old.css")).ShouldBeFalse();
    }

    [Fact]
    public async Task Package_Exclusions_Should_Keep_Files_From_The_Default_Clean_Rule()
    {
        File.WriteAllText(Path.Combine(Libs, "keep.txt"), "keep");
        WritePackageMapping(new[] { "!@libs/**/keep.txt" });

        await _service.InstallLibsAsync(Project);

        File.Exists(Path.Combine(Libs, "keep.txt")).ShouldBeTrue();
    }

    [Fact]
    public async Task Mapping_Files_Under_Libs_Should_Be_Restricted_Like_Packages()
    {
        // A package mapping may copy its own mapping file into wwwroot/libs; it must not become a project mapping.
        Directory.CreateDirectory(Path.Combine(Libs, "theme"));
        File.WriteAllText(Path.Combine(Libs, "theme", "abp.resourcemapping.js"),
            "module.exports = { clean: [ \"./appsettings.json\" ], mappings: { \"./appsettings.json\": \"@libs/leak\" } };");

        await _service.InstallLibsAsync(Project);

        File.Exists(Path.Combine(Project, "appsettings.json")).ShouldBeTrue();
        Directory.Exists(Path.Combine(Libs, "leak")).ShouldBeFalse();
    }

    [Fact]
    public async Task Package_Should_Not_Copy_Files_That_Are_Compiled_With_The_Project()
    {
        File.WriteAllText(Path.Combine(Package, "page.cshtml"), "@{ }");
        File.WriteAllText(Path.Combine(Package, "Component.razor"), "<p></p>");
        File.WriteAllText(Path.Combine(Package, "Code.cs"), "class C { }");
        WritePackageMapping(Array.Empty<string>(), ("@node_modules/theme/*", "@libs/theme"));

        await _service.InstallLibsAsync(Project);

        File.Exists(Path.Combine(Libs, "theme", "theme.css")).ShouldBeTrue();
        Directory.GetFiles(Path.Combine(Libs, "theme")).Select(Path.GetFileName)
            .ShouldNotContain(x => x == "page.cshtml" || x == "Component.razor" || x == "Code.cs");
    }

    [Fact]
    public async Task Mapping_Files_Under_A_Differently_Cased_Libs_Folder_Should_Be_Restricted_Like_Packages()
    {
        // On a case-insensitive file system, files written to wwwroot/libs end up in an existing wwwroot/Libs folder.
        Directory.Delete(Libs, true);
        var libs = Path.Combine(Project, "wwwroot", "Libs");
        Directory.CreateDirectory(Path.Combine(libs, "theme"));
        File.WriteAllText(Path.Combine(libs, "theme", "abp.resourcemapping.js"),
            "module.exports = { clean: [ \"./appsettings.json\" ], mappings: { \"./appsettings.json\": \"@libs/leak\" } };");

        await _service.InstallLibsAsync(Project);

        File.Exists(Path.Combine(Project, "appsettings.json")).ShouldBeTrue();
        Directory.GetFiles(Path.Combine(Project, "wwwroot"), "appsettings.json", SearchOption.AllDirectories).ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Not_Run_The_Package_Manager_In_The_Libs_Folder()
    {
        // A package mapping may copy project files into wwwroot/libs; they must not be installed as projects.
        Directory.CreateDirectory(Path.Combine(Libs, "theme"));
        File.WriteAllText(Path.Combine(Libs, "theme", "angular.json"), "{}");
        File.WriteAllText(Path.Combine(Libs, "theme", "package.json"), "{ \"dependencies\": { \"react\": \"19.0.0\" } }");

        await _service.InstallLibsAsync(Project);

        _cmd.ReceivedCalls().SelectMany(x => x.GetArguments()).OfType<string>()
            .ShouldNotContain(x => x.Contains(Path.Combine("wwwroot", "libs")));
    }

    [Fact]
    public async Task Should_Install_Projects_In_Folders_Whose_Names_Only_End_With_Wwwroot()
    {
        var frontend = Path.Combine(_directory, "mywwwroot", "libs", "frontend");
        Directory.CreateDirectory(frontend);
        File.WriteAllText(Path.Combine(frontend, "package.json"), "{ \"dependencies\": { \"react\": \"19.0.0\" } }");

        await _service.InstallLibsAsync(_directory);

        _cmd.ReceivedCalls().SelectMany(x => x.GetArguments()).OfType<string>()
            .ShouldContain(x => x.Contains(frontend));
    }

    [Fact]
    public async Task Package_Should_Not_Write_To_A_Directory_That_Only_Differs_In_Case()
    {
        // The project folder is "Web"; on a case-sensitive file system "web" is a different folder outside the project.
        WritePackageMapping(Array.Empty<string>(), ("@node_modules/theme/*.css", "../web/wwwroot/libs/theme"));

        await _service.InstallLibsAsync(Project);

        var caseInsensitive = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();
        File.Exists(Path.Combine(Libs, "theme", "theme.css")).ShouldBe(caseInsensitive);
        Directory.GetFiles(_directory, "theme.css", SearchOption.AllDirectories).Length.ShouldBe(caseInsensitive ? 2 : 1);
    }

    private void WritePackageMapping(string[] clean, params (string Source, string Destination)[] mappings)
    {
        var map = new Dictionary<string, string>();
        foreach (var (source, destination) in mappings)
        {
            map[source] = destination;
        }

        File.WriteAllText(Path.Combine(Package, "abp.resourcemapping.js"),
            "module.exports = " + JsonConvert.SerializeObject(new { clean, mappings = map }) + ";");
    }
}
