```json
//[doc-seo]
{
    "Description": "Discover ABP's extensible audit logging system, enabling automated, configurable tracking of web request activities and changes for enhanced security."
}
```

# Audit Logging

[Wikipedia](https://en.wikipedia.org/wiki/Audit_trail): "*An audit trail (also called **audit log**) is a security-relevant chronological record, set of records, and/or destination and source of records that provide documentary evidence of the sequence of activities that have affected at any time a specific operation, procedure, or event*".

ABP provides an **extensible audit logging system** that automates the audit logging by **convention** and provides **configuration** points to control the level of the audit logs.

An **audit log object** (see the Audit Log Object section below) is typically created & saved per web request. It includes;

* **Request & response details** (like URL, Http method, Browser info, HTTP status code... etc.).
* **Performed actions** (controller actions and application service method calls with their parameters).
* **Entity changes** occurred in the web request.
* **Exception** information (if there was an error while executing the request).
* **Request duration** (to measure the performance of the application).

> [Startup templates](../../solution-templates) are configured for the audit logging system which is suitable for most of the applications. Use this document for a detailed control over the audit log system.

## Database Provider Support

* Fully supported by the [Entity Framework Core](../data/entity-framework-core) provider.
* Entity change logging is not supported by the [MongoDB](../data/mongodb) provider. Other features work as expected.

## UseAuditing()

`UseAuditing()` middleware should be added to the ASP.NET Core request pipeline in order to create and save the audit logs. If you've created your applications using [the startup templates](../../solution-templates), it is already added.

## AbpAuditingOptions

`AbpAuditingOptions` is the main [options object](../fundamentals/options.md) to configure the audit log system. You can configure it in the `ConfigureServices` method of your [module](../architecture/modularity/basics.md):

````csharp
Configure<AbpAuditingOptions>(options =>
{
    options.IsEnabled = false; //Disables the auditing system
});
````

Here, a list of the options you can configure:

* `IsEnabled` (default: `true`): A root switch to enable or disable the auditing system. Other options is not used if this value is `false`.
* `HideErrors` (default: `true`): Audit log system hides and write regular [logs](../fundamentals/logging.md) if any error occurs while saving the audit log objects. If saving the audit logs is critical for your system, set this to `false` to throw exception in case of hiding the errors.
* `IsEnabledForAnonymousUsers` (default: `true`): If you want to write audit logs only for the authenticated users, set this to `false`. If you save audit logs for anonymous users, you will see `null` for `UserId` values for these users.
* `AlwaysLogOnException` (default: `true`): If you set to true, it always saves the audit log on an exception/error case without checking other options (except `IsEnabled`, which completely disables the audit logging).
* `IsEnabledForIntegrationServices` (default: `false`): Audit Logging is disabled for [integration services](../api-development/integration-services.md) by default. Set this property as `true` to enable it.
* `IsEnabledForGetRequests` (default: `false`): Safe HTTP methods (GET, HEAD and QUERY) should not make any change in the database normally and the audit log system doesn't save audit log objects for these requests. Set this to `true` to enable it also for the safe requests.
* `DisableLogActionInfo` (default: `false`):If you set to true, Will no longer log `AuditLogActionInfo`.
* `ApplicationName`: If multiple applications are saving audit logs into a single database, set this property to your application name, so you can distinguish the logs of different applications. If you don't set, it will set from the `IApplicationInfoAccessor.ApplicationName` value, which is the entry assembly name by default.
* `IgnoredTypes`: A list of `Type`s to be ignored for audit logging. If this is an entity type, changes for this type of entities will not be saved. This list is also used while serializing the action parameters.
* `EntityHistorySelectors`: A list of selectors those are used to determine if an entity type is selected for saving the entity change. See the section below for details.
* `SaveEntityHistoryWhenNavigationChanges` (default: `true`): If you set to true, it will save entity changes to audit log when any navigation property changes.
* `Contributors`: A list of `AuditLogContributor` implementations. A contributor is a way of extending the audit log system. See the "Audit Log Contributors" section below.
* `AlwaysLogSelectors`: A list of selectors to save the audit logs for the matched criteria. 

### Entity History Selectors

Saving all changes of all your entities would require a lot of database space. For this reason, **audit log system doesn't save any change for the entities unless you explicitly configure it**.

To save all changes of all entities, simply use the `AddAllEntities()` extension method.

````csharp
Configure<AbpAuditingOptions>(options =>
{
    options.EntityHistorySelectors.AddAllEntities();
});
````

`options.EntityHistorySelectors` actually a list of type predicate. You can write a lambda expression to define your filter.

The example selector below does the same of the `AddAllEntities()` extension method defined above:

````csharp
Configure<AbpAuditingOptions>(options =>
{
    options.EntityHistorySelectors.Add(
        new NamedTypeSelector(
            "MySelectorName",
            type =>
            {
                if (typeof(IEntity).IsAssignableFrom(type))
                {
                    return true;
                }
                else
                {
                    return false;
                }
            }
        )
    );
});
````

The condition `typeof(IEntity).IsAssignableFrom(type)` will be `true` for any class implements the `IEntity` interface (this is technically all the entities in your application). You can conditionally check and return `true` or `false` based on your preference.

`options.EntityHistorySelectors` is a flexible and dynamic way of selecting the entities for audit logging. Another way is to use the `Audited` and `DisableAuditing` attributes per entity.

## AbpAspNetCoreAuditingOptions

`AbpAspNetCoreAuditingOptions` is the [options object](../fundamentals/options.md) to configure audit logging in the ASP.NET Core layer. You can configure it in the `ConfigureServices` method of your [module](../architecture/modularity/basics.md):

````csharp
Configure<AbpAspNetCoreAuditingOptions>(options =>
{
    options.IgnoredUrls.Add("/products");
});
````

`IgnoredUrls` is a list of ignored URLs prefixes. In the preceding example, all URLs starting with `/products` will be ignored for audit logging.

`IgnoredHubTypes` is a list of ignored [SignalR](../real-time/signalr.md) hub types. The audited services called by these hubs are still audit logged.

## AbpAspNetCoreAuditingUrlOptions

`AbpAspNetCoreAuditingUrlOptions` is the [options object](../fundamentals/options.md) to configure audit logging in the ASP.NET Core layer. You can configure it in the `ConfigureServices` method of your [module](../architecture/modularity/basics.md):

````csharp
Configure<AbpAspNetCoreAuditingUrlOptions>(options =>
{
    options.IncludeQuery = true;
});
````

Here, a list of the options you can configure:

* `IncludeSchema` (default: `false`): If you set to true, it will include the schema in the URL.
* `IncludeHost` (default: `false`): If you set to true, it will include the host in the URL.
* `IncludeQuery` (default: `false`): If you set to true, it will include the query string in the URL.
* `ExcludedQueryParameters` (default: empty): Names of the query string parameters that are removed from the URL when `IncludeQuery` is `true`, like the tokens of the links sent by email. The names are case insensitive.


## Enabling/Disabling Audit Logging for Services

### Enable/Disable for Controllers & Actions

All the controller actions are logged by default (see `IsEnabledForGetRequests` above for GET requests). 

You can use the `[DisableAuditing]` to disable it for a specific controller type:

````csharp
[DisableAuditing]
public class HomeController : AbpController
{
    //...
}
````

Use `[DisableAuditing]` for any action to control it in the action level:

````csharp
public class HomeController : AbpController
{
    [DisableAuditing]
    public async Task<ActionResult> Home()
    {
        //...
    }

    public async Task<ActionResult> OtherActionLogged()
    {
        //...
    }
}
````

### Hiding Parameter Values

An audited action writes its parameter values into the audit log. Use `[DisableAuditing]` on a parameter when its value is sensitive:

````csharp
public class HomeController : AbpController
{
    public async Task<ActionResult> SetConnectionString([DisableAuditing] string connectionString)
    {
        //...
    }
}
````

The action is still audit logged and the parameter name is still written, but its value is replaced with `null`.

### Enable/Disable for Application Services & Methods

[Application service](../architecture/domain-driven-design/application-services.md) method calls also included into the audit log by default. You can use the `[DisableAuditing]` in service or method level.

#### Enable/Disable for Other Services

Action audit logging can be enabled for any type of class (registered to and resolved from the [dependency injection](../fundamentals/dependency-injection.md)) while it is only enabled for the controllers and the application services by default.

Use `[Audited]` and `[DisableAuditing]` for any class or method that need to be audit logged. In addition, your class can (directly or inherently) implement the `IAuditingEnabled` interface to enable the audit logging for that class by default.

### Enable/Disable for Entities & Properties

An entity is ignored on entity change audit logging in the following cases;

* If you add an entity type to the `AbpAuditingOptions.IgnoredTypes` (as explained before), it is completely ignored in the audit logging system.
* If the object is not an [entity](../architecture/domain-driven-design/entities.md) (not implements `IEntity` directly or inherently - All entities implement this interface by default).
* If entity type is not public.

Otherwise, you can use `Audited` to enable entity change audit logging for an entity:

````csharp
[Audited]
public class MyEntity : Entity<Guid>
{
    //...
}
````

Or disable it for an entity:

````csharp
[DisableAuditing]
public class MyEntity : Entity<Guid>
{
    //...
}
````

Disabling audit logging can be necessary only if the entity is being selected by the `AbpAuditingOptions.EntityHistorySelectors` that explained before.

You can disable auditing only some properties of your entities for a detailed control over the audit logging:

````csharp
[Audited]
public class MyUser : Entity<Guid>
{
    public string Name { get; set; }
        
    public string Email { get; set; }

    [DisableAuditing] //Ignore the Password on audit logging
    public string Password { get; set; }
}
````

Audit log system will save changes for the `MyUser` entity while it ignores the `Password` property which can be dangerous to save for security purposes.

In some cases, you may want to save a few properties but ignore all others. Writing `[DisableAuditing]` for all the other properties would be tedious. In such cases, use `[Audited]` only for the desired properties and mark the entity with the `[DisableAuditing]` attribute:

````csharp
[DisableAuditing]
public class MyUser : Entity<Guid>
{
    [Audited] //Only log the Name change
    public string Name { get; set; }

    public string Email { get; set; }

    public string Password { get; set; }
}
````

#### Ignore Update Audit Properties And Publish Entity Updated Event

The `[DisableAuditing]` attribute supports additional configuration options when applied to **entity properties**.

* **UpdateModificationProps** (default: `true`): When set to `false`, changes to this entity property will not update audit properties (like `LastModificationTime`.
* **PublishEntityEvent** (default: `true`): When set to `false`, changes to this entity property will not publish entity change events (`EntityUpdatedEvent`).


````csharp
public class MyUser : Entity<Guid>
{
    public string Name { get; set; }

    [DisableAuditing(UpdateModificationProps = false, PublishEntityEvent = false)]
    public string ReadCount { get; set; }
}
````

This example will ignore update audit properties and publish entity updated event when the `ReadCount` property is updated.

> The `UpdateModificationProps` and `PublishEntityEvent` only work for [Entity Framework Core](../data/entity-framework-core). It will not work for [MongoDB](../data/mongodb).

## Disabling Audit Properties for a Scope

ABP automatically sets the [audit properties](../architecture/domain-driven-design/entities.md#base-classes--interfaces-for-audit-properties) of your entities, like `CreationTime`, `CreatorId`, `LastModificationTime` and `LastModifierId`. You may want to skip that in some cases, for example, when you import data from another system or update entities in a background job that should not look like a user interaction.

Inject the `IAuditPropertyScopeProvider` service and use its `Disable` method to create a scope:

````csharp
public class ProductImporter : ITransientDependency
{
    private readonly IRepository<Product, Guid> _productRepository;
    private readonly IAuditPropertyScopeProvider _auditPropertyScopeProvider;

    public ProductImporter(
        IRepository<Product, Guid> productRepository,
        IAuditPropertyScopeProvider auditPropertyScopeProvider)
    {
        _productRepository = productRepository;
        _auditPropertyScopeProvider = auditPropertyScopeProvider;
    }

    public async Task UpdateStockCountAsync(Product product, int stockCount)
    {
        using (_auditPropertyScopeProvider.Disable(AuditPropertyTypes.Modification))
        {
            product.StockCount = stockCount;
            await _productRepository.UpdateAsync(product, autoSave: true);
        }
    }
}
````

* `Disable` skips the given properties in the scope. It skips all the audit properties if you don't pass a value. `AuditPropertyTypes` is a flags enum, so you can select a single property (e.g. `AuditPropertyTypes.LastModificationTime`), a group (`Creation`, `Modification` or `Deletion`) or a combination of them.
* `Enable` enables the given properties again inside a `Disable` scope.
* `IsEnabled` returns `true` if none of the given properties is disabled in the current scope.

Scopes can be nested. Disposing a scope restores the previous state.

ABP doesn't set the skipped properties. So, a new entity is saved with the default `CreationTime` value unless you set it yourself. This feature doesn't affect the `EntityVersion` property and it doesn't disable audit logging.

> If you use [Entity Framework Core](../data/entity-framework-core), change the entity and save the changes inside the scope, by setting `autoSave` to `true` as shown above or calling the [SaveChangesAsync](../architecture/domain-driven-design/unit-of-work.md#savechangesasync) method of the current unit of work. ABP sets the audit properties when EF Core detects or saves the changes, so the scope also affects the other pending changes that are detected or saved inside it.

## IAuditingStore

`IAuditingStore` is an interface that is used to save the audit log objects (explained below) by the ABP. If you need to save the audit log objects to a custom data store, you can implement the `IAuditingStore` in your own application and replace using the [dependency injection system](../fundamentals/dependency-injection.md).

`SimpleLogAuditingStore` is used if no audit store was registered. It simply writes the audit object to the standard [logging system](../fundamentals/logging.md).

[The Audit Logging Module](../../modules/audit-logging.md) has been configured in [the startup templates](../../solution-templates) saves audit log objects to a database (it supports multiple database providers). So, most of the times you don't care about how `IAuditingStore` was implemented and used.

## Audit Log Object

An **audit log object** is created for each **web request** by default. An audit log object can be represented by the following relation diagram:

![**auditlog-object-diagram**](../../images/auditlog-object-diagram.png)

* **AuditLogInfo**: The root object with the following properties:
  * `ApplicationName`: When you save audit logs of different applications to the same database, this property is used to distinguish the logs of the applications.
  * `UserId`: Id of the current user, if the user has logged in.
  * `UserName`: User name of the current user, if the user has logged in (this value is here to not depend on the identity module/system for lookup).
  * `TenantId`: Id of the current tenant, for a multi-tenant application.
  * `TenantName`: Name of the current tenant, for a multi-tenant application.
  * `ExecutionTime`: The time when this audit log object has been created.
  * `ExecutionDuration`: Total execution duration of the request, in milliseconds. This can be used to observe the performance of the application.
  * `ClientId`: Id of the current client, if the client has been authenticated. A client is generally a 3rd-party application using the system over an HTTP API.
  * `ClientName`: Name of the current client, if available.
  * `ClientIpAddress`: IP address of the client/user device.
  * `CorrelationId`: Current [Correlation Id](./correlation-id.md). Correlation Id is used to relate the audit logs written by different applications (or microservices) in a single logical operation.
  * `BrowserInfo`: Browser name/version info of the current user, if available.
  * `HttpMethod`: HTTP method of the current request (GET, POST, PUT, DELETE... etc.).
  * `HttpStatusCode`: HTTP response status code for this request.
  * `Url`: URL of the request.
* **AuditLogActionInfo**: An audit log action is typically a controller action or an [application service](../architecture/domain-driven-design/application-services.md) method call during the web request. One audit log may contain multiple actions. An action object has the following properties:
  * `ServiceName`: Name of the executed controller/service.
  * `MethodName`: Name of the executed method of the controller/service.
  * `Parameters`: A JSON formatted text representing the parameters passed to the method.
  * `ExecutionTime`: The time when this method was executed.
  * `ExecutionDuration`: Duration of the method execution, in milliseconds. This can be used to observe the performance of the method.
* **EntityChangeInfo**: Represents a change of an entity in this web request. An audit log may contain zero or more entity changes. An entity change has the following properties:
  * `ChangeTime`: The time when the entity was changed.
  * `ChangeType`: An enum with the following fields: `Created` (0), `Updated` (1) and `Deleted` (2).
  * `EntityId`: Id of the entity that was changed.
  * `EntityTenantId`: Id of the tenant this entity belongs to.
  * `EntityTypeFullName`: Type (class) name of the entity with full namespace (like *Acme.BookStore.Book* for the Book entity).
* **EntityPropertyChangeInfo**: Represents a change of a property of an entity. An entity change info (explained above) may contain one or more property change with the following properties:
  * `NewValue`: New value of the property. It is `null` if the entity was deleted.
  * `OriginalValue`: Old/original value before the change. It is `null` if the entity was newly created.
  * `PropertyName`: The name of the property on the entity class.
  * `PropertyTypeFullName`: Type (class) name of the property with full namespace.
* **Exception**: An audit log object may contain zero or more exception. In this way, you can get a report of the failed requests.
* **Comment**: An arbitrary string value to add custom messages to the audit log entry. An audit log object may contain zero or more comments.

> When the [Audit Logging Module](../../modules/audit-logging.md) persists exceptions, it uses `AbpExceptionHandlingOptions` to convert them. `SendExceptionsDetailsToClients`, `SendStackTraceToClients` and `SendExceptionDataToClientTypes` therefore also control the exception details stored in audit logs, not only the details sent to clients. Review these options when audit logs may contain sensitive information. See the [Exception Handling](../fundamentals/exception-handling.md#abpexceptionhandlingoptions) document for configuration details.

In addition to the standard properties explained above, `AuditLogInfo`, `AuditLogActionInfo` and `EntityChangeInfo` objects implement the `IHasExtraProperties` interface, so you can add custom properties to these objects.

### Methods Returning IAsyncEnumerable

A method returning `IAsyncEnumerable<T>` does its work when the returned sequence is enumerated. So, if such a method is audited, the method call and each enumeration of the returned sequence are recorded as separate actions:

* The action of the method call is recorded like for other methods.
* The action of an enumeration has the `AsyncEnumeration` extra property set to `true`, and its `ExecutionDuration` is the duration of the whole enumeration, regardless of the number of items. The exceptions and the entity changes during the enumeration are also recorded.
* If there is no current audit log scope when the sequence is enumerated (for example, in a background job), the enumeration is saved as a separate audit log.

A controller action is audited by the auditing action filter, which records the method call, while the returned sequence is enumerated after the action, when the result is written to the response. If the controller is intercepted by the auditing interceptor (for example, an application service exposed as an [Auto API Controller](../api-development/auto-controllers.md)), the enumeration is also recorded as an action of the audit log of the web request. Otherwise (for example, a controller derived from `AbpController`), only the method call is recorded.

## Audit Log Contributors

You can extend the auditing system by creating a class that is derived from the `AuditLogContributor` class which defines the `PreContribute` and the `PostContribute` methods.

The only pre-built contributor is the `AspNetCoreAuditLogContributor` class which sets the related properties for an HTTP request.

A contributor can set properties and collections of the `AuditLogInfo` class to add more information.

Example:

````csharp
public class MyAuditLogContributor : AuditLogContributor
{
    public override void PreContribute(AuditLogContributionContext context)
    {
        var currentUser = context.ServiceProvider.GetRequiredService<ICurrentUser>();
        context.AuditInfo.SetProperty(
            "MyCustomClaimValue",
            currentUser.FindClaimValue("MyCustomClaim")
        );
    }

    public override void PostContribute(AuditLogContributionContext context)
    {
        context.AuditInfo.Comments.Add("Some comment...");
    }
}
````

* `context.ServiceProvider` can be used to resolve services from the [dependency injection](../fundamentals/dependency-injection.md).
* `context.AuditInfo` can be used to access to the current audit log object to manipulate it.

After creating such a contributor, you must add it to the `AbpAuditingOptions.Contributors` list:

````csharp
Configure<AbpAuditingOptions>(options =>
{
    options.Contributors.Add(new MyAuditLogContributor());
});
````

## IAuditLogScope & IAuditingManager

This section explains the `IAuditLogScope` & `IAuditingManager` services for advanced use cases.

An **audit log scope** is an [ambient scope](../../ambient-context-pattern.md) that **builds** and **saves** an audit log object (explained before). By default, an audit log scope is created for a web request by the Audit Log Middleware (see `UseAuditing()` section above).

### Access to the Current Audit Log Scope

Audit log contributors, was explained above, is a global way of manipulating the audit log object. It is good if you can get a value from a service.

If you need to manipulate the audit log object in an arbitrary point of your application, you can access to the current audit log scope and get the current audit log object (independent of how the scope is managed). Example:

````csharp
public class MyService : ITransientDependency
{
    private readonly IAuditingManager _auditingManager;

    public MyService(IAuditingManager auditingManager)
    {
        _auditingManager = auditingManager;
    }

    public async Task DoItAsync()
    {
        var currentAuditLogScope = _auditingManager.Current;
        if (currentAuditLogScope != null)
        {
            currentAuditLogScope.Log.Comments.Add(
                "Executed the MyService.DoItAsync method :)"
            );
            
            currentAuditLogScope.Log.SetProperty("MyCustomProperty", 42);
        }
    }
}
````

Always check if `_auditingManager.Current` is null or not, because it is controlled in an outer scope and you can't know if an audit log scope was created before calling your method.

### Manually Create an Audit Log Scope

You rarely need to create a manual audit log scope, but if you need, you can create an audit log scope using the `IAuditingManager` as like in the following example:

````csharp
public class MyService : ITransientDependency
{
    private readonly IAuditingManager _auditingManager;

    public MyService(IAuditingManager auditingManager)
    {
        _auditingManager = auditingManager;
    }

    public async Task DoItAsync()
    {
        using (var auditingScope = _auditingManager.BeginScope())
        {
            try
            {
                //Call other services...
            }
            catch (Exception ex)
            {
                //Add exceptions
                _auditingManager.Current.Log.Exceptions.Add(ex);
                throw;
            }
            finally
            {
                //Always save the log
                await auditingScope.SaveAsync();
            }
        }
    }
}
````

You can call other services, they may call others, they may change entities and so on. All these interactions are saved as a single audit log object in the finally block.

## The Audit Logging Module

The Audit Logging Module basically implements the `IAuditingStore` to save the audit log objects to a database. It supports multiple database providers. This module is added to the startup templates by default.

See [the Audit Logging Module document](../../modules/audit-logging.md) for more about it.
