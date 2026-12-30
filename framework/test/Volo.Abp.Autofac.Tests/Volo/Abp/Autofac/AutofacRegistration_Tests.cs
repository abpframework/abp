using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Autofac;
using Autofac.Builder;
using Autofac.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.Modularity;
using Volo.Abp.Testing;
using Xunit;

namespace Volo.Abp.Autofac;

public class AutofacRegistration_Tests : AbpIntegratedTest<AutofacRegistration_Tests.TestModule>
{
    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    [Fact]
    public void Should_Resolve_AnyKey_Keyed_Service_With_Any_Key()
    {
        // AnyKey registration should be resolvable with any key value.
        var serviceWithKeyA = GetRequiredKeyedService<IAnyKeyService>("keyA");
        var serviceWithKeyB = GetRequiredKeyedService<IAnyKeyService>("keyB");
        var serviceWithKeyC = GetRequiredKeyedService<IAnyKeyService>(42);

        serviceWithKeyA.ShouldNotBeNull();
        serviceWithKeyB.ShouldNotBeNull();
        serviceWithKeyC.ShouldNotBeNull();

        serviceWithKeyA.ShouldBeOfType<AnyKeyServiceImpl>();
        serviceWithKeyB.ShouldBeOfType<AnyKeyServiceImpl>();
        serviceWithKeyC.ShouldBeOfType<AnyKeyServiceImpl>();
    }

    [Fact]
    public void Should_Pass_Correct_Key_To_Keyed_Factory()
    {
        var serviceA = GetRequiredKeyedService<IKeyedFactoryService>("alpha");
        var serviceB = GetRequiredKeyedService<IKeyedFactoryService>("beta");

        serviceA.Key.ShouldBe("alpha");
        serviceB.Key.ShouldBe("beta");
    }

    [Fact]
    public void Should_Not_Dispose_Instance_Registration_When_Scope_Disposed()
    {
        // Resolve the pre-registered singleton instance.
        var instance = GetRequiredKeyedService<IDisposableInstance>("instance");
        instance.ShouldNotBeNull();
        instance.IsDisposed.ShouldBeFalse();

        // The same instance should be returned from a child scope.
        using (var scope = ServiceProvider.CreateScope())
        {
            var scopedInstance = scope.ServiceProvider.GetRequiredKeyedService<IDisposableInstance>("instance");
            scopedInstance.ShouldBeSameAs(instance);
        }

        // After the scope is disposed, the singleton instance should still be alive.
        instance.IsDisposed.ShouldBeFalse();

        // It should also be the same static instance registered in the module.
        instance.ShouldBeSameAs(TestModule.DisposableInstanceForTest);
    }

    [Fact]
    public void Should_Resolve_Standard_Keyed_Services()
    {
        var big = GetRequiredKeyedService<ITypedCache>("big");
        var small = GetRequiredKeyedService<ITypedCache>("small");

        big.ShouldBeOfType<BigTypedCache>();
        small.ShouldBeOfType<SmallTypedCache>();

        big.Get("test").ShouldBe("big:test");
        small.Get("test").ShouldBe("small:test");
    }

    [Fact]
    public void Should_Add_Keyed_Service_Middleware_Once_When_Populated_Multiple_Times()
    {
        var services = new ServiceCollection();
        services.AddSingleton(GetRequiredService<IModuleContainer>());
        services.AddKeyedTransient<ITypedCache, BigTypedCache>("big");

        var containerBuilder = new ContainerBuilder();
        var factory = new AbpAutofacServiceProviderFactory(containerBuilder);
        factory.CreateBuilder(services);
        factory.CreateBuilder(services);

        var middlewareCounts = new List<int>();
        containerBuilder.ComponentRegistryBuilder.Registered += (_, args) =>
        {
            if (!args.ComponentRegistration.Services.OfType<global::Autofac.Core.KeyedService>().Any(x => x.ServiceType == typeof(ITypedCache)))
            {
                return;
            }

            args.ComponentRegistration.PipelineBuilding += (_, pipeline) =>
                middlewareCounts.Add(pipeline.Middleware.Count(x => x.GetType().Name == "KeyedServiceMiddleware"));
        };

        using var container = containerBuilder.Build();

        container.ResolveKeyed<ITypedCache>("big").ShouldBeOfType<BigTypedCache>();
        middlewareCounts.ShouldNotBeEmpty();
        middlewareCounts.ShouldAllBe(x => x == 1);
    }

    [Fact]
    public void Should_Inject_Keyed_Services_With_Custom_Constructor_Finders_When_Autofac_Populates_First()
    {
        var services = new ServiceCollection();
        services.AddSingleton(GetRequiredService<IModuleContainer>());
        services.AddKeyedTransient<ITypedCache, BigTypedCache>("big");

        var containerBuilder = new ContainerBuilder();
        containerBuilder.Populate(Array.Empty<ServiceDescriptor>());
        new AbpAutofacServiceProviderFactory(containerBuilder).CreateBuilder(services);

        containerBuilder.RegisterType<TypedCacheConsumer>()
            .FindConstructorsWith(type => new[] { type.GetConstructor(Type.EmptyTypes)! })
            .Named<TypedCacheConsumer>("without-cache");
        containerBuilder.RegisterType<TypedCacheConsumer>()
            .FindConstructorsWith(type => new[] { type.GetConstructor(new[] { typeof(ITypedCache) })! })
            .Named<TypedCacheConsumer>("with-cache");

        using var container = containerBuilder.Build();

        container.ResolveNamed<TypedCacheConsumer>("without-cache").Cache.ShouldBeNull();
        container.ResolveNamed<TypedCacheConsumer>("with-cache").Cache.ShouldBeOfType<BigTypedCache>();
    }

    [Fact]
    public void Should_Inject_Keyed_Services_When_Populate_Is_Retried_After_A_Failure()
    {
        var services = new ServiceCollection();
        services.AddSingleton(GetRequiredService<IModuleContainer>());
        services.AddKeyedTransient<ITypedCache, BigTypedCache>("big");

        var shouldFail = true;
        var containerBuilder = new ContainerBuilder();
        containerBuilder.ComponentRegistryBuilder.Register(RegistrationBuilder.ForType<BigTypedCache>()
            .FindConstructorsWith(type => shouldFail ? throw new AbpException("Failed to find constructors.") : type.GetConstructors())
            .CreateRegistration());

        var factory = new AbpAutofacServiceProviderFactory(containerBuilder);
        Should.Throw<AbpException>(() => factory.CreateBuilder(services));

        shouldFail = false;
        factory.CreateBuilder(services);
        containerBuilder.RegisterType<TypedCacheConsumer>();

        using var container = containerBuilder.Build();

        container.Resolve<TypedCacheConsumer>().Cache.ShouldBeOfType<BigTypedCache>();
    }

    [DependsOn(typeof(AbpAutofacModule))]
    public class TestModule : AbpModule
    {
        public static DisposableInstance DisposableInstanceForTest { get; } = new();

        public override void ConfigureServices(ServiceConfigurationContext context)
        {
            // AnyKey registration: this service can be resolved with any key.
            context.Services.AddKeyedTransient<IAnyKeyService, AnyKeyServiceImpl>(
                Microsoft.Extensions.DependencyInjection.KeyedService.AnyKey);

            // Keyed factory registration: the factory receives the actual key used for resolution.
            context.Services.Add(ServiceDescriptor.KeyedTransient<IKeyedFactoryService>(
                Microsoft.Extensions.DependencyInjection.KeyedService.AnyKey,
                (sp, key) => new KeyedFactoryServiceImpl(key)));

            // Instance registration with keyed service (ExternallyOwned should prevent Autofac from disposing it).
            context.Services.AddKeyedSingleton<IDisposableInstance>("instance", DisposableInstanceForTest);

            // Standard keyed type registrations.
            context.Services.AddKeyedTransient<ITypedCache, BigTypedCache>("big");
            context.Services.AddKeyedTransient<ITypedCache, SmallTypedCache>("small");
        }
    }

    public interface IAnyKeyService
    {
    }

    public class AnyKeyServiceImpl : IAnyKeyService
    {
    }

    public interface IKeyedFactoryService
    {
        object Key { get; }
    }

    public class KeyedFactoryServiceImpl : IKeyedFactoryService
    {
        public object Key { get; }

        public KeyedFactoryServiceImpl(object key)
        {
            Key = key;
        }
    }

    public interface IDisposableInstance
    {
        bool IsDisposed { get; }
    }

    public class DisposableInstance : IDisposableInstance, IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose()
        {
            IsDisposed = true;
        }
    }

    public interface ITypedCache
    {
        string Get(string key);
    }

    public class BigTypedCache : ITypedCache
    {
        public string Get(string key) => $"big:{key}";
    }

    public class SmallTypedCache : ITypedCache
    {
        public string Get(string key) => $"small:{key}";
    }

    public class TypedCacheConsumer
    {
        public ITypedCache Cache { get; }

        public TypedCacheConsumer()
        {
        }

        public TypedCacheConsumer([FromKeyedServices("big")] ITypedCache cache)
        {
            Cache = cache;
        }
    }
}
