using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Volo.Abp.AzureServiceBus;
using Xunit;

namespace Volo.Abp.EventBus.Azure;

public class AbpAzureEventBusOptionsValidator_Tests
{
    [Fact]
    public async Task Should_Reject_A_Topic_With_An_Unknown_Connection()
    {
        var exception = await Should.ThrowAsync<OptionsValidationException>(() => GetOptionsAsync(options =>
        {
            options.Topics.Add(new AzureEventBusTopicOptions { TopicName = "Orders", ConnectionName = "SecondConnection" });
        }));

        exception.Message.ShouldContain("SecondConnection");
    }

    [Fact]
    public async Task Should_Reject_A_Topic_That_Inherits_An_Unknown_Connection()
    {
        var exception = await Should.ThrowAsync<OptionsValidationException>(() => GetOptionsAsync(options =>
        {
            options.ConnectionName = "Missing";
            options.Topics.Add(new AzureEventBusTopicOptions { TopicName = "Orders" });
        }));

        exception.Message.ShouldContain("Missing");
    }

    [Fact]
    public async Task Should_Reject_A_Topic_Without_A_Name()
    {
        await Should.ThrowAsync<OptionsValidationException>(() => GetOptionsAsync(options =>
        {
            options.Topics.Add(new AzureEventBusTopicOptions { TopicName = " " });
        }));
    }

    [Fact]
    public async Task Should_Reject_Topics_Without_The_Default_Topic_Name()
    {
        await Should.ThrowAsync<OptionsValidationException>(() => GetOptionsAsync(options =>
        {
            options.TopicName = null;
            options.Topics.Add(new AzureEventBusTopicOptions { TopicName = "Orders" });
        }));
    }

    [Fact]
    public async Task Should_Accept_Topics_With_Known_Or_Omitted_Connections()
    {
        var options = await GetOptionsAsync(
            options =>
            {
                options.Topics.Add(new AzureEventBusTopicOptions { TopicName = "Orders", ConnectionName = "SecondConnection" });
                options.Topics.Add(new AzureEventBusTopicOptions { TopicName = "Payments" });
            },
            connections => connections["SecondConnection"] = new ClientConfig());

        options.Topics.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Not_Check_The_Connections_Of_A_Custom_Connection_Pool()
    {
        await GetOptionsAsync(
            options => options.Topics.Add(new AzureEventBusTopicOptions { TopicName = "Orders", ConnectionName = "SecondConnection" }),
            connectionPool: Substitute.For<IConnectionPool>());
    }

    [Fact]
    public async Task Should_Not_Validate_The_Options_Without_Topics_And_Mappings()
    {
        var services = CreateServices(options => options.TopicName = null);
        services.AddSingleton<IConfigureOptions<AbpAzureServiceBusOptions>>(
            new ConfigureOptions<AbpAzureServiceBusOptions>(_ => throw new InvalidOperationException("The connections are read.")));

        await using (var serviceProvider = services.BuildServiceProvider())
        {
            serviceProvider.GetRequiredService<IOptions<AbpAzureEventBusOptions>>().Value.TopicName.ShouldBeNull();
        }
    }

    [Fact]
    public async Task Should_Be_Registered_By_The_Module()
    {
        using (var application = await AbpApplicationFactory.CreateAsync<AbpEventBusAzureModule>())
        {
            application.Services.ShouldContain(x =>
                x.ServiceType == typeof(IValidateOptions<AbpAzureEventBusOptions>) &&
                x.ImplementationType == typeof(AbpAzureEventBusOptionsValidator));
        }
    }

    private static async Task<AbpAzureEventBusOptions> GetOptionsAsync(
        Action<AbpAzureEventBusOptions> configureOptions,
        Action<AzureServiceBusConnections> configureConnections = null,
        IConnectionPool connectionPool = null)
    {
        var services = CreateServices(configureOptions);
        services.Configure<AbpAzureServiceBusOptions>(options => configureConnections?.Invoke(options.Connections));
        if (connectionPool != null)
        {
            services.AddSingleton(connectionPool);
        }
        else
        {
            services.AddSingleton<IConnectionPool, ConnectionPool>();
        }

        await using (var serviceProvider = services.BuildServiceProvider())
        {
            return serviceProvider.GetRequiredService<IOptions<AbpAzureEventBusOptions>>().Value;
        }
    }

    private static IServiceCollection CreateServices(Action<AbpAzureEventBusOptions> configureOptions)
    {
        var services = new ServiceCollection();
        services.Configure<AbpAzureEventBusOptions>(options =>
        {
            options.TopicName = "DefaultTopic";
            options.SubscriberName = "DefaultSubscriber";
            options.Topics = new List<AzureEventBusTopicOptions>();
            configureOptions(options);
        });
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<AbpAzureEventBusOptions>, AbpAzureEventBusOptionsValidator>());
        return services;
    }
}
