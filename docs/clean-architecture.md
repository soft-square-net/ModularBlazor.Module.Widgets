# Clean Architecture in this module

This module follows [Ardalis Clean Architecture](https://github.com/ardalis/CleanArchitecture), adapted to what a
ModularBlazor runtime module is: an assembly set that the host loads into a collectible load context, maps under
`/api/widgets`, and can unload again. The layout comes from the platform's Content module.

## The layers

```
src/
  WebApi.Modules.Widgets.Core/            Core       (ModuleLayer Domain)
    Settings/WidgetsPolicy.cs                the aggregate: current version + history rows, rules (DomainException)
    Settings/WidgetSettings.cs               the settings document, its validation and the starter (Widget, WidgetOptions)
    Settings/WidgetAreas.cs WidgetTypes.cs   the closed lists
    Rendering/WidgetHtml.cs                  widget -> encoded HTML fragment (pure)
  WebApi.Modules.Widgets.UseCases/        UseCases   (ModuleLayer Application)
    WidgetsPermissions.cs WidgetsOptions.cs ResultExtensions.cs
    Behaviors/LoggingBehavior.cs             Mediator pipeline behaviour
    Settings/                                get, save, history, restore (command/query + handler each)
    Public/                                  GetPublicPageQuery and IWidgetSource (Content/Seo, implemented in Infrastructure)
    Events/WidgetsEvents.cs                  widgets.changed.v1
  WebApi.Modules.Widgets.Infrastructure/  Infrastructure
    Data/WidgetsDbContext.cs              a TenantDbContext (schema "widgets", tenant filter, outbox)
    Data/Config/                             one IEntityTypeConfiguration per entity
    Data/WidgetsHistory.cs                   the history read model
    Http/HttpWidgetSource.cs                 Content lists and Seo related through the gateway
    Data/Migrations/<Provider>/              one migration set per database engine
    InfrastructureServiceExtensions.cs       AddInfrastructureServices()
  WebApi.Modules.Widgets.Web/             Web: the entry assembly and composition root (ModuleLayer Module)
    WidgetsModule.cs                      IRuntimeModule: manifest, permissions, settings, ConfigureServices
    Configurations/                          ServiceConfigs (all registrations), MediatorConfig
    WidgetsRoutes.cs                      the only ICarterModule: the route table
    Settings/ Public/                        one endpoint class per route (REPR)
    Extensions/                              ResultExtensions (Result -> HTTP), WidgetsProblemsFilter
```

| Layer | Holds | Knows about |
| --- | --- | --- |
| Core | Aggregates and their rules (throwing `DomainException`), entity specifications | the platform's SharedKernel (`AggregateRoot`, `IRepository`) and Ardalis.Specification |
| UseCases | One folder per use case: a command or query and its handler, returning an `Ardalis.Result`; DTOs; permissions; settings | Core; the platform's contracts (`IAccessScopes`, `IGrantStore`); Mediator.Abstractions |
| Infrastructure | EF Core: the DbContext, mappings, migrations | Core; the platform's data layer (`TenantDbContext`, `EfRepository`) |
| Web | The module entry, registrations, routes, endpoints, HTTP mapping of results | everything above; ASP.NET Core, Carter, the Mediator source generator |

## Dependency rules

```
Core  <-  UseCases  <-  Web
  ^                      |
  +---  Infrastructure <-+
```

- Core references nothing of the module. UseCases references Core only. Infrastructure references Core only.
- Web references UseCases and Infrastructure and is the only place that wires them together (`ServiceConfigs`).
- UseCases never touches EF Core: handlers get `IRepository<T>` / `IReadRepository<T>` (the platform registers EF
  repositories for them) and query with specifications from Core.
- Endpoints contain no logic: bind the request, `ISender.Send` a command or query, map the `Result` to HTTP.
- Repositories save immediately (`AddAsync`, `UpdateAsync`, `DeleteAsync`); there is no unit of work. Domain events
  (raised with `Raise(...)` in an aggregate, handled by an `IDomainEventHandler<T>`) go through the platform's
  `TenantDbContext` dispatcher in the same save, not through the mediator.
- Failures a caller should see are `Result` statuses: `NotFound` (404), `Forbidden` (403), `Unauthorized` (401),
  `Conflict` (409), `Invalid` (400). A broken domain rule is a `DomainException`; `WidgetsProblemsFilter` turns it,
  and EF concurrency conflicts, into 409 problems.
- Optimistic concurrency: an aggregate that callers edit carries a `Version` (a concurrency token); edits and deletes
  send back the version they read.

### Rules that come from the platform

- **No module type in a host-wide cache.** Do not inject `ILogger<T>` with a module type `T` (the host's logger
  factory caches by type): take `ILoggerFactory` and create the logger by name, as `LoggingBehavior` does. Register
  module services in `ConfigureServices` (the module's own container), never in the host's.
- **Host-shared packages are compile-only.** The Module SDK references WebApi.Contracts, SharedKernel, Data, EF Core,
  Ardalis.Specification and Carter with `ExcludeAssets=runtime`; the host provides them. Never ship a copy.
- **Private packages are fine when they keep no host-side state.** Mediator (source-generated: its handler table is
  code in the Web assembly) and Ardalis.Result are copied into the module output and unload with it. Avoid packages
  the host already ships (FluentValidation, for example): the module would share the host's copy and its caches.
- **Only the entry assembly is scanned.** The runtime maps the `ICarterModule` types of the assembly that holds the
  `IRuntimeModule`, which is Web, so endpoints live there.
- **Check that it unloads.** After the module has served requests, `POST /api/admin/modules/widgets/unload` and
  then `GET /api/admin/modules/unloading` should come back empty within a few seconds.

## Adding a feature

A new action, say a widget type "tags" (the closed lists are in `WidgetTypes` and `WidgetAreas`):

1. **Core**: the type in `WidgetTypes`, its option rules in `Widget.Validate`, its HTML in `WidgetHtml`. A new query
   shape is a specification next to the aggregate.
2. **UseCases**: the data it needs behind `IWidgetSource` (a method), and its case in `PublicHandlers.RenderAsync`.
   Add a permission to `WidgetsPermissions` if it needs a new one.
3. **Web**: for a new route, an `IEndpoint` class with a static `Map` that sends the command and returns
   `Results<Ok<T>, ProblemHttpResult>`; then one line in `WidgetsRoutes`. Name it `Widgets_<Operation>`: generated
   clients take their method names from it.
4. **Infrastructure**, if the model changed: the mapping in `Data/Config`, then a migration for every provider (see
   the README) and `dotnet ef migrations has-pending-model-changes` per provider. The settings document is JSON, so a
   new type or option does not change the schema.
5. **Client**: export the OpenAPI document again (README, "Building") and build: `WidgetsClient` gains the method. Use
   it from a page in `Module.Widgets` (pages inherit `WidgetsPageBase`: `Api`, `RunAsync`, readable errors).
6. **Tests**: the rule in `UnitTests/Core`, the handler in `UnitTests/UseCases`, a new mapping or source call in
   `IntegrationTests`.

Handlers are found by the Mediator source generator at compile time; there is nothing to register. Services that
several handlers share are registered in `ServiceConfigs`.
