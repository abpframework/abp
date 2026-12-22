using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Shouldly;
using Volo.Abp.AspNetCore.Bundling;
using Volo.Abp.AspNetCore.Bundling.Scripts;
using Volo.Abp.AspNetCore.Bundling.Styles;
using Volo.Abp.DependencyInjection;
using Volo.Abp.VirtualFileSystem;
using Xunit;

namespace Volo.Abp.AspNetCore.Mvc.UI.Bundling;

public class BundleManagerBase_WatchSourceFiles_Tests
{
    [Fact]
    public async Task Should_Rebuild_Bundle_When_A_Watched_Source_File_Changes()
    {
        var fileProvider = new TriggerableFileProvider();
        var bundler = new CountingBundler();
        var dynamicFileProvider = new DynamicFileProvider();
        var bundleManager = CreateBundleManager(new AbpBundlingOptions(), fileProvider, bundler, dynamicFileProvider);

        var files = await bundleManager.GetStyleBundleFilesAsync("TestBundle");
        await bundleManager.GetStyleBundleFilesAsync("TestBundle");

        fileProvider.WatchedFilters.ShouldBe(new[] { "/a.css", "/b.css" });
        bundler.BundleCount.ShouldBe(1);

        fileProvider.Change("/a.css");

        dynamicFileProvider.GetFileInfo("/wwwroot" + files[0].FileName).Exists.ShouldBeFalse();

        await bundleManager.GetStyleBundleFilesAsync("TestBundle");

        bundler.BundleCount.ShouldBe(2);
        dynamicFileProvider.GetFileInfo("/wwwroot" + files[0].FileName).Exists.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Build_And_Reuse_Bundle_Without_Watching_When_Disabled()
    {
        var fileProvider = new TriggerableFileProvider();
        var bundler = new CountingBundler();
        var dynamicFileProvider = new DynamicFileProvider();
        var bundleManager = CreateBundleManager(new AbpBundlingOptions { WatchSourceFiles = false }, fileProvider, bundler, dynamicFileProvider);

        var files = await bundleManager.GetStyleBundleFilesAsync("TestBundle");
        await bundleManager.GetStyleBundleFilesAsync("TestBundle");

        fileProvider.WatchedFilters.ShouldBeEmpty();
        bundler.BundleCount.ShouldBe(1);
        files.Count.ShouldBe(1);
        dynamicFileProvider.GetFileInfo("/wwwroot" + files[0].FileName).Exists.ShouldBeTrue();
    }

    private static TestBundleManager CreateBundleManager(
        AbpBundlingOptions options,
        IFileProvider fileProvider,
        CountingBundler bundler,
        IDynamicFileProvider dynamicFileProvider)
    {
        options.StyleBundles.Add("TestBundle", bundle => bundle.AddFiles("/a.css", "/b.css"));

        return new TestBundleManager(
            Microsoft.Extensions.Options.Options.Create(options),
            Microsoft.Extensions.Options.Options.Create(new AbpBundleContributorOptions()),
            bundler,
            bundler,
            new ServiceCollection().AddTransient<IAbpLazyServiceProvider, AbpLazyServiceProvider>().BuildServiceProvider(),
            dynamicFileProvider,
            new BundleCache(),
            fileProvider);
    }

    private class TestBundleManager : BundleManagerBase
    {
        private readonly IFileProvider _fileProvider;

        public TestBundleManager(
            IOptions<AbpBundlingOptions> options,
            IOptions<AbpBundleContributorOptions> contributorOptions,
            IScriptBundler scriptBundler,
            IStyleBundler styleBundler,
            System.IServiceProvider serviceProvider,
            IDynamicFileProvider dynamicFileProvider,
            IBundleCache bundleCache,
            IFileProvider fileProvider)
            : base(options, contributorOptions, scriptBundler, styleBundler, serviceProvider, dynamicFileProvider, bundleCache)
        {
            _fileProvider = fileProvider;
        }

        public override bool IsBundlingEnabled()
        {
            return true;
        }

        protected override bool IsMinficationEnabled()
        {
            return false;
        }

        protected override IFileProvider GetFileProvider()
        {
            return _fileProvider;
        }
    }

    private class CountingBundler : IScriptBundler, IStyleBundler
    {
        public int BundleCount { get; private set; }

        public string FileExtension => "css";

        public BundleResult Bundle(IBundlerContext context)
        {
            BundleCount++;
            return new BundleResult("/* bundle " + BundleCount + " */");
        }
    }

    private class TriggerableFileProvider : IFileProvider
    {
        private readonly Dictionary<string, CancellationTokenSource> _changeTokenSources = new();

        public List<string> WatchedFilters { get; } = new();

        public IFileInfo GetFileInfo(string subpath)
        {
            return new NotFoundFileInfo(subpath);
        }

        public IDirectoryContents GetDirectoryContents(string subpath)
        {
            return NotFoundDirectoryContents.Singleton;
        }

        public IChangeToken Watch(string filter)
        {
            WatchedFilters.Add(filter);
            var changeTokenSource = new CancellationTokenSource();
            _changeTokenSources[filter] = changeTokenSource;
            return new CancellationChangeToken(changeTokenSource.Token);
        }

        public void Change(string filter)
        {
            _changeTokenSources[filter].Cancel();
        }
    }
}
