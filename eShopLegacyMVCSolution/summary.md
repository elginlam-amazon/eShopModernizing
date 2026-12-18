# eShopLegacyMVC solution: .NET Framework 4.6.1 / 4.7.2 → .NET 10 upgrade

## Result

`dotnet build` exits 0 with 0 errors and 0 warnings for each project:

| Project | Before | After |
| --- | --- | --- |
| `eShopLegacy.Utilities` | .NET Framework 4.6.1 class library (classic csproj) | SDK-style, `net10.0;netstandard2.0` |
| `src/eShopLegacyMVC` | ASP.NET MVC 5 + Web API 2 on .NET Framework 4.7.2, EF6, Autofac.Mvc5/WebApi2, System.Web.Optimization, Application Insights 2.9 | ASP.NET Core MVC on `net10.0`, EF Core 10.0.16, Autofac 9 via `Autofac.Extensions.DependencyInjection` 11 |
| `eShopPorted` | ASP.NET Core 2.2 on `net461`, EF Core 2.2 | ASP.NET Core on `net10.0`, EF Core 10.0.16, Autofac 9 / AED 11 |

`dotnet list package --vulnerable --include-transitive` reports no vulnerable packages. The solution has no test projects.

## What changed

### eShopLegacy.Utilities
- `Serializing.SerializeBinary` / `DeserializeBinary` used `BinaryFormatter`. The `BinaryFormatter` implementation was removed in .NET 9+ and always throws `PlatformNotSupportedException`.
  - `netstandard2.0` (for .NET Framework callers): unchanged `BinaryFormatter` behaviour.
  - `net10.0`: serializes the runtime type of the input to UTF-8 JSON with `System.Text.Json`. `DeserializeBinary` returns a `JsonElement`.
- `GenerateAssemblyInfo=false` so the existing `Properties/AssemblyInfo.cs` stays the single source of assembly attributes.

### eShopLegacyMVC
- Project file: SDK-style `Microsoft.NET.Sdk.Web`. `packages.config`, `Web.config`, `Web.Debug/Release.config`, `Views/Web.config`, `ApplicationInsights.config`, `Global.asax(.cs)` and `App_Start/*` were removed.
- Static files (`Content`, `Scripts`, `Images`, `fonts`, `Pics`, `favicon.ico`) moved to `wwwroot` (git mv, history kept). They are served with `MapStaticAssets` (fingerprinting and compression on .NET 10).
- `Global.asax` → `Program.cs`:
  - `RegisterContainer` → `AutofacServiceProviderFactory` + `ConfigureContainer` with the existing `ApplicationModule(useMockData)`.
  - `Database.SetInitializer(CatalogDBInitializer)` → at startup (when `UseMockData` is false) `CatalogDBInitializer.InitializeDatabase` runs `EnsureCreated()` and seeds only when the database was just created. This matches the old `CreateDatabaseIfNotExists` behaviour.
  - `Application_BeginRequest` (log4net `activityid` / `requestinfo` properties) → inline middleware. `WebRequestInfo` now reads the request through `IHttpContextAccessor`. `ActivityIdHelper` and `WebRequestInfo` moved to `RequestLogContext.cs`.
  - `Session_Start` → ASP.NET Core session (`AddDistributedMemoryCache` + `AddSession`) plus middleware that stores `MachineName` / `SessionStartTime` the first time a session is seen. The layout reads them with `Context.Session.GetString`.
  - `<globalization culture="en-US">` → `UseRequestLocalization` fixed to en-US.
  - Global `HandleErrorAttribute` → `UseExceptionHandler("/Error")` outside Development, served by the new `ErrorController`, which renders the existing `Views/Shared/Error.cshtml`.
  - MVC default route and Web API routes → `MapControllerRoute` + attribute routes.
- Configuration: `appSettings` / `connectionStrings` → `appsettings.json` (`ConnectionStrings:CatalogDBContext`, `UseMockData`, `UseCustomizationData`). `launchSettings.json` keeps the old IIS Express port 52429.
- EF6 → EF Core 10:
  - `CatalogDBContext` takes `DbContextOptions` and is registered with `AddDbContext` (removed from the Autofac module). The model uses the `ModelBuilder` / `EntityTypeBuilder` API and `HasOne().WithMany().HasForeignKey().IsRequired()`. `Price` gets explicit `HasPrecision(18,2)`, the old EF6 default.
  - `CatalogType.Id` and `CatalogBrand.Id` are now `ValueGeneratedNever()`. EF6 silently ignored the sequence ids the seeder assigned because the columns were identity columns. EF Core would try to insert them and fail. On a fresh database the ids are the same (1..n) either way.
  - `Database.SqlQuery<long>` → `SqlQueryRaw<long>("SELECT NEXT VALUE FOR … AS Value").AsEnumerable().Single()`. `AsEnumerable()` stops EF from wrapping the query in a subquery, where SQL Server does not allow `NEXT VALUE FOR`. `ExecuteSqlCommand` → `ExecuteSqlRaw`.
  - `HostingEnvironment.ApplicationPhysicalPath` → `IWebHostEnvironment.ContentRootPath` for `Setup/*`, and `WebRootPath` for `Pics`. Script paths use `Path.Combine`, so they also work on Linux.
- Controllers: `System.Web.Mvc` / `System.Web.Http` → `Microsoft.AspNetCore.Mvc`:
  - `HttpStatusCodeResult(BadRequest)` → `BadRequest()`, `HttpNotFound()` → `NotFound()`, `[Bind(Include=…)]` → `[Bind(…)]`, `Request.Url.Scheme` → `Request.Scheme`.
  - `Server.MapPath("~/Pics")` → `Path.Combine(WebRootPath, "Pics")`.
  - The Web API `BrandsController` and `FilesController` are now `ControllerBase` with `api/[controller]` attribute routes. JSON keeps PascalCase property names, as Web API 2 and MVC 5 produced, through `PropertyNamingPolicy = null`.
- Views:
  - `_ViewImports.cshtml` was added.
  - `@Styles.Render` / `@Scripts.Render` → explicit `<link>` / `<script>` tags with `asp-append-version`, so `BundleConfig` was removed.
  - `Html.Partial` → `await Html.PartialAsync`.
  - `ActionLink("…", "Index", null, new { @class })` now uses named `routeValues:` / `htmlAttributes:` arguments. Without them, ASP.NET Core would pick the `controllerName` overload and put the CSS class into the URL.
  - Asset paths were fixed to match the real file-name case (`~/Images/…`, `Site.css`) so they also resolve on case-sensitive Linux file systems.
- log4net 2.0.10 → 3.6.0 with the existing `log4Net.xml`, which is now copied to the output folder. The `XmlConfigurator` attribute now names `log4Net.xml` (the real file-name case), and the log file path uses `/`.

### eShopPorted
- `net461` → `net10.0`. Dropped packages: `Autofac.Mvc5`, `WebGrease`, `Antlr4` (unused) and `Newtonsoft.Json` / `Microsoft.CSharp` (unused). EF Core moved from 2.2.6 to 10.0.16, Autofac to 9.3.5 and AED to 11.0.3. `Microsoft.EntityFrameworkCore.Design` is now `PrivateAssets=all`.
- `WebHost.CreateDefaultBuilder` → `Host.CreateDefaultBuilder` + `AutofacServiceProviderFactory`. `IServiceProvider ConfigureServices` (no longer supported) → `void ConfigureServices` + `ConfigureContainer(ContainerBuilder)`. `IHostingEnvironment` → `IWebHostEnvironment`, `AddMvc/UseMvc` → `AddControllersWithViews` + `UseRouting/UseEndpoints`.
- `PicController` was ported from `System.Web.Mvc` to ASP.NET Core. `app.config` (`gcServer`) became `<ServerGarbageCollection>`, and `Views/Web.config` was removed.

### Solution
- All three projects use the SDK-style project type GUID in `eShopLegacyMVC.sln`.

## Behaviour changes to be aware of
- `GET api/files` on .NET 10 returns JSON (`application/octet-stream`) instead of a `BinaryFormatter` payload. Any client that deserialized the old binary format must change.
- eShopLegacyMVC now creates and seeds the database at startup instead of on first database access. If SQL Server is unreachable, the app fails at startup instead of on the first request.
- Web API responses are JSON only. Web API 2 also negotiated XML when asked through `Accept: application/xml`.
- `GET /api` (`CatalogController2`) now returns the JSON message. In MVC 5, `Json()` without `JsonRequestBehavior.AllowGet` made that GET fail.

## Next steps
- Logging: log4net was kept and moved to a non-vulnerable version, which is the interim option in the logging guidance. The recommended follow-up is to move to `Microsoft.Extensions.Logging` (for example with Serilog file sinks) and map `activityid` / `requestinfo` to logging scopes.
- Bundling: there is no runtime bundling now, and the views reference the individual files. If minified bundles are wanted, pick a front-end bundler (esbuild is the default suggestion) and wire it into the build.
- Application Insights: the old `ApplicationInsights.config` had no instrumentation key, so it was dropped. If telemetry is needed, add `Microsoft.ApplicationInsights.AspNetCore` or Azure Monitor OpenTelemetry with a connection string kept in configuration or secrets.
- Connection strings point at `(localdb)\MSSQLLocalDB` with Integrated Security, which is Windows-only. Microsoft.Data.SqlClient encrypts by default, so non-local servers may need `TrustServerCertificate`/certificates. Set per-environment connection strings through environment variables or secrets for test and prod.
- `EnsureCreated()` does not use migrations. If this database schema must evolve, introduce EF Core migrations. Existing EF6-created databases still have identity columns on `CatalogType`/`CatalogBrand`. That is harmless because the app never inserts into those tables after seeding.
- These existing eShopPorted issues were left unchanged because they predate this upgrade:
  - The views have no `_ViewImports.cshtml`, so tag helpers and `~/` URL resolution are off.
  - The layout uses lowercase `~/images/…` paths.
  - `PicController` builds the picture path from an empty web root (`webRoot = ""`).
  - `ActionLink(…, null, new { @class })` in its views binds to the `controllerName` overload.
- No Dockerfile or docker-compose file exists in this solution, so no image tags needed updating.
