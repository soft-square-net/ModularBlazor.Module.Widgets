# ModularBlazor.Module.Widgets

Widgets for the public site: a tenant-managed **sidebar**, **home-page widgets** and **related posts**. A runtime module
of the [ModularBlazor](https://github.com/soft-square-net/ModularBlazor.Platform) platform, in
[Ardalis Clean Architecture](https://github.com/ardalis/CleanArchitecture) layers (generated from the
`platform-module-ca` template).

Module.Site (the public site) asks this module, once per page, which widgets the page has and gets finished, encoded
HTML fragments back. Editors change the widgets as one versioned settings document per tenant, with history and restore.
> **Status: phases W1 (server) and W2 (admin pages).** The settings model, the admin API, the anonymous public page, the
> event and the typed client are done, and so are the admin pages in `src/Module.Widgets`: `/widgets` (the editor: per
> area add, reorder, switch off, titles in Arabic and English, options) and `/widgets/history` (versions, open, restore),
> with a "Widgets" menu entry and Arabic texts. The contract with Module.Site is binding on both sides.
> no pages and no menu entry yet. The contract with Module.Site is binding on both sides.

## How it works

- **Areas** are named places on a page kind (a closed list): `home.after-list`, `home.sidebar`, `section.sidebar`,
  `tag.sidebar`, `post.sidebar`, `post.after-body`. The page kind is the part before the dot: `home`, `section`, `tag`, `post`.
- **Widgets** are placed in areas, in order. Each has an `id` (unique in the settings), a `type` (a closed list),
  `enabled`, a per-language `title` (a heading; none: no heading) and `options`.

| Type | Options | Shows |
| --- | --- | --- |
| `latest` | `limit` 1 to 20 (default 5), `termId` (optional) | The newest posts, of all or of one section term; on a post page, never the post itself |
| `section` | `termId` (required), `limit` | The newest posts of a section term |
| `related` | `limit` | Posts related to the page's post: Module.Seo's `/api/seo/related` when it answers with posts, otherwise the newest of the post's section. Only in `post.*` areas |
| `standings` | `tournamentId`, `teamId`, `limit` | The top `limit` rows of each table of a **published tournament** of the Tournament module (`ModularBlazor.Module.Tournament`), as the module's own finished HTML. Needs `tournamentId`; `teamId` keeps only the table that team is in. Left out when the module is not installed or has nothing to show |
| `next-matches` | `tournamentId`, `teamId`, `limit` | The next `limit` matches not yet played, of the tournament or of one team. Same source and rules |
| `featured-properties` | `purpose` (`sale` or `rent`), `city`, `propertyType`, `base`, `limit` (at most 12 shown) | Cards of the **featured** listings on the market of the Real Estate module (`ModularBlazor.Module.RealEstate`), as the module's own finished HTML from `/api/realestate/public/widgets/featured`. `base` is where the site shows the listings (default `/{language}/properties`). Left out when the module is not installed or has nothing to show |
| `latest-properties` | the same | The newest listings on the market, from `/api/realestate/public/widgets/latest`. Same rules |
| `text` | `text` per language (at most 1000 characters, plain text: no `<` or `>`) | One paragraph per line |

- **Settings are versioned.** A tenant that never saved is at **version 0**, the starter: a related list in
  `post.after-body` (title «اقرأ أيضًا» / "Read also") and the newest posts in `home.sidebar` and `post.sidebar`
  («آخر الأخبار» / "Latest news"). Every save is the next version and keeps the previous one in the history (who, when,
  a note); restoring an earlier version saves it again as the newest, so the history only grows. A save must say the
  version it was based on: if someone saved since, it is refused (409).
- **Validation** (400 with every problem): unknown area or type, limits, ids, language codes, text length and markup,
  `section` without its term, `related` outside a post area, at most 20 widgets per area and 100 in all.
- **Event** `widgets.changed.v1` `{ "tenant": "acme", "version": 4 }` goes through the platform's outbox in the same
  save as the settings. Module.Site renews the tenant's cache stamp on it.

## API (under `/api/widgets`)

| Method and route | Permission | What |
| --- | --- | --- |
| `GET /settings` | `widgets.read` | `{ version, areas: { "<area>": [ { id, type, enabled, title: {ar,en}, options } ] }, updatedAt, updatedBy }` |
| `PUT /settings` `{ version, areas, comment? }` | `widgets.manage` | Saves the next version. 400 invalid, 409 someone saved since |
| `GET /settings/history?page=&pageSize=` | `widgets.manage` | `{ items: [ { version, savedBy, savedAt, comment } ], page, pageSize, total }`, newest first |
| `GET /settings/history/{version}` | `widgets.manage` | One saved version, as `GET /settings` |
| `POST /settings/restore/{version}` | `widgets.manage` | Saves that version again as the newest; 404 if there is none |
| `GET /posts/{post}/overrides` | `widgets.place` or `widgets.read` | What is switched off on one post: `{ postPublicId, version, hideAreas, hideWidgets, updatedAt, updatedBy }`; version 0 = nothing |
| `PUT /posts/{post}/overrides` `{ version, hideAreas, hideWidgets }` | `widgets.place` | Only `post.sidebar` / `post.after-body` can be hidden; widget ids that are not in the current settings are dropped; nothing hidden removes the row. 400 invalid, 409 someone saved since |
| `DELETE /posts/{post}/overrides` | `widgets.place` | Switches everything back on; safe to repeat (204) |
| `GET /public/page?kind=&post=&section=&lang=` | anonymous (tenant from the host or `X-Tenant`) | The widgets of a page, below |

The tenant of the admin calls comes from the token. Permissions: `widgets.read`, `widgets.manage`, `widgets.place` (places the ContentDesigner `widget-area` block and edits a post's overrides; not implied by `widgets.manage`). A saved override also publishes `widgets.changed.v1` with the extra field `postPublicId`, so Module.Site renews its cache. The public `page` answer already leaves out what the asked post switched off.

### The public page

`GET /api/widgets/public/page?kind={home|section|tag|post}&post={publicId}&section={termId}&lang={language}` answers

```json
{ "version": 3,
  "areas": {
    "home.sidebar":    [ { "id": "w1", "type": "latest",  "html": "<section class=\"mud-widget mud-widget-latest\" data-widget=\"latest\">…</section>" } ],
    "post.after-body": [ { "id": "w2", "type": "related", "html": "…" } ] } }
```

- Only the areas of the asked `kind` that hold at least one widget with something to show are returned. `lang` is
  required (a language code like `ar` or `en-GB`); `post` and `section` are optional.
- `html` is a finished fragment: every value HTML-encoded, no script, no `style` attribute, no event handlers; links are
  site paths (`/ar/...`) or https. The box is `<section class="mud-widget mud-widget-{type}" data-widget="{type}">`; the
  heading is `<h2 class="mud-widget-title">`; Module.Site owns the CSS.
- No widgets for the page (nothing configured, every widget disabled or empty): **404 problem whose detail starts
  `No widgets: `**. A plain 404 or 401 means the module is not installed. `Cache-Control: no-store`.
- **A widget whose source fails is dropped, never the page**: the module reads Content's
  `/api/content/public/lists/{language}[/terms/{id}]` and Module.Seo's `/api/seo/related` through the gateway with a
  short timeout (`Widgets:RequestTimeoutSeconds`, default 5), and a missing, slow or failing source leaves just that
  widget out. Text widgets need no source. Seo's addresses get the language folder (`/news/x` becomes `/ar/news/x`).
- The widgets of the page are filled in at the same time.

## Settings

Section `Widgets`, changed on the Host Modules page:

| Setting | Default | |
| --- | --- | --- |
| `Widgets:ApiBaseUrl` | empty | The gateway's address, like `Site:ApiBaseUrl` (for example `http://localhost:5080`). Empty: no list widget can be filled (text widgets still show, otherwise the public page answers `No widgets: …`) |
| `Widgets:RequestTimeoutSeconds` | 5 | How long one call to Content or Seo may take |
| `Widgets:MaxPageSize` | 100 | The largest history page |

## Layout

```
src/WebApi.Modules.Widgets.Core/             Core: WidgetsPolicy (versioned settings), WidgetSettings (validation, starter), WidgetHtml (rendering)
src/WebApi.Modules.Widgets.UseCases/         use cases: settings (get, save, history, restore), the public page, IWidgetSource, the event
src/WebApi.Modules.Widgets.Infrastructure/   data: WidgetsDbContext, mappings, tenant migrations per database provider; HttpWidgetSource (Content, Seo)
src/WebApi.Modules.Widgets.Web/              entry assembly: IRuntimeModule, the Carter route table, one REPR endpoint class per route
src/openapi/widgets.json                     the module's OpenAPI document, exported from Web (see "Building")
src/WebApi.Modules.Widgets.Client/           typed API client, generated by NSwag from that document: a hidden client module
src/Module.Widgets/                          Blazor client module (W2: the editor and history pages, i18n ar/en)
tests/         UnitTests (Core, UseCases; NSubstitute) and IntegrationTests (Infrastructure on SQLite, the HTTP source on a stubbed gateway)
playground/    Aspire AppHost: the platform (from a Platform checkout) with this module, see "Developing"
docs/          clean-architecture.md: layers, dependency rules, adding a feature
```

The module's id, route prefix and database schema are `widgets`. Tables (schema `widgets`): `policies` (one row per
tenant, the current settings as JSON), `policy_versions` (every saved version, written once), and the platform's
`integration_outbox` and `integration_inbox`.

## Building

```bash
dotnet build
```

```bash
dotnet test
```

The platform packages come from the soft-square-net GitHub Packages feed, which needs a token to restore even though
the packages are public: create a personal access token (classic) with `read:packages` and put it in the environment
as `GITHUB_PACKAGES_TOKEN` (`NuGet.Config` reads it). The platform version is pinned in `global.json` (the Module SDK)
and `tests/Directory.Build.props` (preview.34, the version Module.Site and Module.Content build on).

Tools that need the platform's source run from a checkout of
[ModularBlazor.Platform](https://github.com/soft-square-net/ModularBlazor.Platform). Add a migration for every
database provider after a model change:

```powershell
./src/WebApi/scripts/Add-Migration.ps1 -Project <this repo>/src/WebApi.Modules.Widgets.Infrastructure -Name <Name> `
    -MigrationsDir Data/Migrations -Namespace soft.square.net.WebApi.Modules.Widgets.Infrastructure.Data.Migrations
```

After an endpoint change, export the module's OpenAPI document again (the entry project is `Web`). The next build of
`WebApi.Modules.Widgets.Client` regenerates the typed client from it (NSwag); commit both, so client changes show
up in review:

```powershell
./src/WebApi/scripts/Export-ModuleOpenApi.ps1 -Project <this repo>/src/WebApi.Modules.Widgets.Web -ModuleId widgets `
    -Output <this repo>/src/openapi/widgets.json
```

## Installing

The server part is the build output of `WebApi.Modules.Widgets.Web` (`bin/<Configuration>/net10.0`: every layer
plus the private Mediator and Ardalis.Result). Zip it and upload it on the client's Host Modules page
(`/host-modules`, as a platform admin), then activate it: the tenant migrations run per tenant, the routes are mapped
under `/api/widgets`. Set `Widgets:ApiBaseUrl` to the gateway's address, and grant `widgets.read` / `widgets.manage` (and `widgets.place` to the people who design posts).

The client parts are two assemblies, uploaded on the client's Client Modules page (`/client-modules`), the API
client first: `soft.square.net.WebApi.Modules.Widgets.Client.dll` (hidden; other client modules may depend on it) and
`soft.square.net.Module.Widgets.dll` (the admin pages: editor and history).

## Developing

`playground/` is a small Aspire AppHost: PostgreSQL, the identity service, one WebApi and the Blazor client, with this
module in it. It builds the platform from source, from a
[ModularBlazor.Platform](https://github.com/soft-square-net/ModularBlazor.Platform) checkout next to this repo:

```
<workspace>/Platform               git clone https://github.com/soft-square-net/ModularBlazor.Platform Platform
<workspace>/Module.Widgets      this repo
```

(another location: `--property:PlatformRoot=<path>/`). It uses the platform lab's ports (identity 5090, API 5080,
client 5070), so stop the lab and any other playground first.

```bash
dotnet run --project playground --launch-profile dev
```

| Profile | What it does |
| --- | --- |
| `dev` (default) | The WebApi loads the module straight from `src/WebApi.Modules.Widgets.Web/bin/<Configuration>/net10.0` (`Modules:Local`), and the client parts from their build output (`ClientModules:Local`), Development only: installed and active on start. Change code, rebuild, restart the `webapi` resource in the dashboard |
| `install` | The platform starts without the module, as in production; upload `playground/out/widgets.zip` on http://localhost:5070/host-modules (sign in as the dev platform admin) and activate it, then the two dlls in `playground/out/client/` on http://localhost:5070/client-modules, the API client first |

In Development the platform seeds the tenants `acme` and `globex`. The playground grants the module's permissions in
`acme` to the dev accounts through `Access:DevGrants`: `acme-admin@modular.local` gets `widgets.*`,
`editor@modular.local` gets `widgets.read`. Their passwords are in the platform's
`WebApi.Identity.Server/appsettings.Development.json`. The API is browsable at http://localhost:5080/scalar.
Content and Seo are not in the playground, so list widgets are left out there and the public page answers
`No widgets: …` until they are installed and `Widgets:ApiBaseUrl` is set.

Data stays in the Docker volume `widgets-playground-data` and in `playground/.data`; delete both to start over.

## Branches

Trunk-based: `main` always builds an installable module; short-lived `feat/...` and `fix/...` branches; a release is
a tag such as `v1.2.0`.

---

<div dir="rtl" lang="ar">

## بالعربية (ملخّص)

وحدة **الودجات** للموقع العام: شريط جانبي وودجات للصفحة الرئيسية ومقالات ذات صلة، تُدار لكل مستأجر (tenant) في وثيقة
إعدادات واحدة ذات إصدارات مع سجلّ وإمكانية الاستعادة. يطلب Module.Site من هذه الوحدة مرة لكل صفحة فيحصل على مقاطع HTML
جاهزة ومُرمَّزة (بلا سكربت). المناطق: `home.after-list` و`home.sidebar` و`section.sidebar` و`tag.sidebar` و`post.sidebar`
و`post.after-body`؛ والأنواع: `latest` و`section` و`related` و`text`. الصلاحيات: `widgets.read` و`widgets.manage` و`widgets.place` (وضع كتلة منطقة الودجات في المقال المصمَّم وإخفاء ودجات مقال بعينه).
الودجة التي يفشل مصدرها تُحذف وحدها ولا تتأثر الصفحة. هذه هي المرحلة W1 (الخادم)؛ صفحات الإدارة في المرحلة W2.

</div>
