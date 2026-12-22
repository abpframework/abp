```json
//[doc-seo]
{
    "Description": "Learn how to integrate Azure Service Bus as a distributed event bus provider in your ABP Framework project with this comprehensive guide."
}
```

# Distributed Event Bus Azure Integration

> This document explains **how to configure the [Azure Service Bus](https://azure.microsoft.com/en-us/services/service-bus/)** as the distributed event bus provider. See the [distributed event bus document](../distributed) to learn how to use the distributed event bus system

## Installation

Use the ABP CLI to add [Volo.Abp.EventBus.Azure](https://www.nuget.org/packages/Volo.Abp.EventBus.Azure) NuGet package to your project:

* Install the [ABP CLI](../../../../cli) if you haven't installed before.
* Open a command line (terminal) in the directory of the `.csproj` file you want to add the `Volo.Abp.EventBus.Azure` package.
* Run `abp add-package Volo.Abp.EventBus.Azure` command.

If you want to do it manually, install the [Volo.Abp.EventBus.Azure](https://www.nuget.org/packages/Volo.Abp.EventBus.Azure) NuGet package to your project and add `[DependsOn(typeof(AbpEventBusAzureModule))]` to the [ABP module](../../../architecture/modularity/basics.md) class inside your project.

## Configuration

You can configure using the standard [configuration system](../../../fundamentals/configuration.md), like using the `appsettings.json` file, or using the [options](../../../fundamentals/options.md) classes.

### `appsettings.json` file configuration

This is the simplest way to configure the Azure Service Bus settings. It is also very strong since you can use any other configuration source (like environment variables) that is [supported by the AspNet Core](https://docs.microsoft.com/en-us/aspnet/core/fundamentals/configuration/).

**Example: The minimal configuration to connect to Azure Service Bus Namespace with default configurations**

````json
{
  "Azure": {
    "ServiceBus": {
      "Connections": {
        "Default": {
          "ConnectionString": "Endpoint=sb://sb-my-app.servicebus.windows.net/;SharedAccessKeyName={%{{{Policy Name}}}%};SharedAccessKey={}"
        }
      }
    },
    "EventBus": {
      "ConnectionName": "Default",
      "SubscriberName": "MySubscriberName",
      "TopicName": "MyTopicName",
      "IsServiceBusDisabled": false
    }
  }
}
````

* `MySubscriberName` is the name of this subscription, which is used as the **Subscriber** on the Azure Service Bus.
* `MyTopicName` is the **topic name**.

See [the Azure Service Bus document](https://docs.microsoft.com/en-us/azure/service-bus-messaging/service-bus-queues-topics-subscriptions) to understand these options better.

#### Connections

If you need to connect to another Azure Service Bus Namespace the Default, you need to configure the connection properties.

**Example: Declare two connections and use one of them for the event bus**

````json
{
  "Azure": {
    "ServiceBus": {
      "Connections": {
        "Default": {
          "ConnectionString": "Endpoint=sb://sb-my-app.servicebus.windows.net/;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey={%{{{SharedAccessKey}}}%}"
        },
        "SecondConnection": {
          "ConnectionString": "Endpoint=sb://sb-my-app.servicebus.windows.net/;SharedAccessKeyName={%{{{Policy Name}}}%};SharedAccessKey={%{{{SharedAccessKey}}}%}"
        }
      }
    },
    "EventBus": {
      "ConnectionName": "SecondConnection",
      "SubscriberName": "MySubscriberName",
      "TopicName": "MyTopicName"
    }
  }
}
````

This allows you to use multiple Azure Service Bus namespaces in your application, and select one of them as the default connection of the event bus. See [Multiple Topics](#multiple-topics) to use a different connection for a topic.

You can use any of the [ServiceBusAdministrationClientOptions](https://docs.microsoft.com/en-us/dotnet/api/azure.messaging.servicebus.administration.servicebusadministrationclientoptions?view=azure-dotnet), [ServiceBusClientOptions](https://docs.microsoft.com/en-us/dotnet/api/azure.messaging.servicebus.servicebusclientoptions?view=azure-dotnet), [ServiceBusProcessorOptions](https://docs.microsoft.com/en-us/dotnet/api/azure.messaging.servicebus.servicebusprocessoroptions?view=azure-dotnet) properties for the connection.

**Example: Specify the Admin, Client and Processor options**

````json
{
  "Azure": {
    "ServiceBus": {
      "Connections": {
        "Default": {
          "ConnectionString": "Endpoint=sb://sb-my-app.servicebus.windows.net/;SharedAccessKeyName={%{{{Policy Name}}}%};SharedAccessKey={}",
          "Admin": {
            "Retry": {
              "MaxRetries": 3
            }
          },
          "Client": {
            "RetryOptions": {
              "MaxRetries": 1
            }
          },
          "Processor": {
            "AutoCompleteMessages": true,
            "ReceiveMode": "ReceiveAndDelete"
          }
        }
      }
    },
    "EventBus": {
      "ConnectionName": "Default",
      "SubscriberName": "MySubscriberName",
      "TopicName": "MyTopicName"
    }
  }
}
````

#### Multiple Topics

Use `Topics` to subscribe to more topics besides `TopicName`, and `EventTopicMap` to publish an event to one of them. The key of `EventTopicMap` is the [event name](../distributed#event-name).

> The configuration system uses `:` as the section separator, so map an event whose name contains `:` in the code, like `options.EventTopicMap["Orders:Created"] = "Orders";`.

**Example: Publish order events to a separate topic**

````json
{
  "Azure": {
    "EventBus": {
      "ConnectionName": "Default",
      "SubscriberName": "MySubscriberName",
      "TopicName": "MyTopicName",
      "Topics": [
        {
          "TopicName": "Orders",
          "SubscriberName": "MyOrdersSubscriberName",
          "ConnectionName": "SecondConnection"
        }
      ],
      "EventTopicMap": {
        "MyProject.OrderCreated": "Orders"
      }
    }
  }
}
````

* Unless `IsServiceBusDisabled` is `true`, the application subscribes to `TopicName` and every topic in `Topics`. When `Topics` is set and the application is initialized asynchronously (as the startup templates do), all the subscriptions are created on startup before consuming any message, and the application fails to start if they can't be created. Otherwise, each subscription is created in the background before it's consumed. `Topics` and `EventTopicMap` are validated on startup even if `IsServiceBusDisabled` is `true`.
* A topic doesn't keep the messages for a subscription created later. On the first deployment of a new topic, the outbox may publish an event before the subscription is created, so create the subscriptions in advance, or deploy the subscribing applications first.
* `SubscriberName` and `ConnectionName` of a topic are optional. They fall back to the `SubscriberName` and `ConnectionName` of the event bus. With the built-in connection pool, a `ConnectionName` must be defined in `Azure:ServiceBus:Connections`, as shown in the [Connections](#connections) section. If a connection is used for more than one topic, its connection string must not contain `EntityPath`.
* Events that are not in `EventTopicMap` are published to `TopicName`. An event can be mapped to a topic that is not configured. It is published with the `ConnectionName` of the event bus, and the application doesn't subscribe to it. A topic that is configured with more than one connection can't be mapped. Topic names are case-insensitive.
* The outbox resolves the topic of an event when it publishes the event, so changing `EventTopicMap` also changes the topic of the events that are still in the outbox.
* The inbox identifies a message of the default topic by its message id as before, and a message of the other topics by its connection name, topic name and message id. Don't rename these topics and connections, or change which topic is the default one, while the inbox still keeps the messages received from them. Otherwise, the inbox may handle a message received before once more, or skip a new message.
* Every subscription receives its own copy of a message. If an application has more than one subscription that receives the same message, its handlers may be triggered more than once, and the inbox can't prevent it when the copies arrive at the same time.
* When the outbox publishes events in batches (`AbpEventBusBoxesOptions.BatchPublishOutboxEvents`, enabled by default), the outbox events are deleted only after all topics of a batch are published. If publishing to one topic fails, the events of the other topics that were already published may be published again on the next try. Use the inbox on the receiving side to discard them, or disable `BatchPublishOutboxEvents` in advance to publish and delete the events one by one.

### The Options Classes

`AbpAzureServiceBusOptions` and `AbpAzureEventBusOptions` classes can be used to configure the connection strings and event bus options for Azure Service Bus.

Set `AbpAzureEventBusOptions.IsServiceBusDisabled` to `true`, or set `Azure:EventBus:IsServiceBusDisabled` in the configuration, to skip Azure Service Bus initialization. The default value is `false`.

You can configure this options inside the `ConfigureServices` of your [module](../../../architecture/modularity/basics.md).

**Example: Configure the connection**

````csharp
Configure<AbpAzureServiceBusOptions>(options =>
{
    options.Connections.Default.ConnectionString = "Endpoint=sb://sb-my-app.servicebus.windows.net/;SharedAccessKeyName={%{{{Policy Name}}}%};SharedAccessKey={}";
    options.Connections.Default.Admin.Retry.MaxRetries = 3;
    options.Connections.Default.Client.RetryOptions.MaxRetries = 1;
});
````

Use `TokenCredential` instead of `ConnectionString` if you want to use custom credential.

````csharp
Configure<AbpAzureServiceBusOptions>(options =>
{
    options.Connections.Default.FullyQualifiedNamespace = "sb-my-app.servicebus.windows.net";
    options.Connections.Default.TokenCredential = new DefaultAzureCredential();
});
````

Using these options classes can be combined with the `appsettings.json` way. Configuring an option property in the code overrides the value in the configuration file.
