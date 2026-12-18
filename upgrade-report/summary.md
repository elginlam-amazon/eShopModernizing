# 🚀 Executive Report: eShopLegacyMVC Solution Upgrade to .NET 10  

> ⚠ **Baseline build skipped.** The solution contains .NET Framework projects, which build and run their tests only on Windows and cannot be built in the Linux upgrade container, so the original code was not built or tested before the upgrade. The original code was not confirmed to build or pass its tests before the upgrade, so a build or test failure after the upgrade may already have existed. To tell the two apart, build and test the original code on Windows.

  
## 1. 📋 Executive Summary  
  
The eShopLegacyMVC solution was upgraded from .NET Framework 4.6.1 / 4.7.2 to **.NET 10 (`net10.0`)** in one automated run of about 12 minutes (03:59 to 04:11 UTC, 18 Dec 2026). The legacy ASP.NET MVC 5 / Web API 2 / Entity Framework 6 application was ported to ASP.NET Core MVC with EF Core 10. The partly ported `eShopPorted` app moved from ASP.NET Core 2.2 to .NET 10. The shared utility library now builds for both .NET 10 and .NET Standard 2.0.  
  
- ✅ **Outcome:** all 3 projects build with **0 errors and 0 warnings**.  
- 🔒 **Security:** `dotnet list package --vulnerable --include-transitive` reports **no vulnerable packages**.  
- ⚠️ **Not verified:** the original code was never built or tested (.NET Framework cannot build in the Linux container). The solution has **no test projects**, and the app was not started. Runtime behaviour therefore still needs to be checked by hand.  
  
## 2. 🏗️ Application Changes  
  
| Project | Before | After |  
| --- | --- | --- |  
| 📦 `eShopLegacy.Utilities` | .NET Framework 4.6.1 class library, classic csproj | SDK-style, `net10.0;netstandard2.0` |  
| 🌐 `src/eShopLegacyMVC` | ASP.NET MVC 5 + Web API 2 on .NET Framework 4.7.2, EF6, Autofac.Mvc5/WebApi2, System.Web.Optimization, Application Insights 2.9 | ASP.NET Core MVC on `net10.0`, EF Core 10.0.16, Autofac 9.3.5 with Autofac.Extensions.DependencyInjection 11.0.3 |  
| 🌐 `eShopPorted` | ASP.NET Core 2.2 on `net461`, EF Core 2.2.6 | ASP.NET Core on `net10.0`, EF Core 10.0.16, Autofac 9.3.5 / AED 11.0.3 |  
  
- 🧭 **Startup:** in the old `MvcApplication` (Global.asax) class, `Application_Start` registered Autofac, Web API, MVC routes, filters and bundles, and set the EF6 database initializer. `Session_Start` stored machine name and session start time. `Application_BeginRequest` pushed log4net request context. All of this now lives in `Program.cs`.  
- 🗄️ **Data access:** `CatalogDBContext`, `CatalogDBInitializer` (create-if-not-exists plus seeding from SQL sequences and CSV files) and `CatalogItemHiLoGenerator` were moved from EF6 to EF Core 10.  
- 🔁 **Behaviour changes:**  
  - `GET api/files` returns JSON instead of a BinaryFormatter payload, because BinaryFormatter is removed in .NET 9+.  
  - The database is created and seeded at startup instead of on first access.  
  - Web API responses are JSON only. XML content negotiation is no longer available.  
- 🗑️ **Removed:** Application Insights 2.9 (the old config had no instrumentation key) and runtime bundling (`BundleConfig`).  
  
## 3. 🛠️ Tools Used  
  
- ⚙️ **.NET SDK 10.0.405:** restore, build and the NuGet vulnerability audit.  
- 🔄 **Microsoft .NET Upgrade Assistant 1.0.518.26217:** in-place framework upgrade with SDK-style conversion and package upgrades.  
  - ✅ `eShopLegacy.Utilities`: 10 steps succeeded, 1 skipped.  
  - ✅ `eShopPorted`: 12 steps succeeded, 137 skipped. It flagged `Autofac.Mvc5` as incompatible with `net10.0`.  
  - ❌ `eShopLegacyMVC`: the tool threw `InvalidProjectFileException` because `Microsoft.WebApplication.targets` is missing on Linux, so **this project was not converted**. Its summary line still reported "0 failed". Kiro converted the project by hand.  
- 🤖 **Kiro CLI 3.12.1 with model `claude-opus-5.5`:** finished the migration in 1 attempt. It converted the projects, ported code, fixed builds, cleared warnings and wrote reports.  
  - 📚 Used the .NET migration knowledge base, including Remoting/BinaryFormatter, bundling, logging, EF Core and Global.asax guidance.  
  - 🧠 Used CodeKB to map the pre-upgrade code.  
  - 🔌 Had the Microsoft Learn and Context7 MCP servers available.  
  
## 4. 💻 Code Changes  
  
- 📊 **Scope:** 32 files modified, 8 added and 14 deleted. Another 96 static asset files were moved into `wwwroot` with `git mv`, so their history is kept.  
- 📦 **eShopLegacy.Utilities:**  
  - `Serializing` keeps BinaryFormatter on `netstandard2.0` and uses `System.Text.Json` on `net10.0`, separated with `#if NETSTANDARD2_0`.  
  - The redundant `Microsoft.CSharp` and `DataSetExtensions` package references were dropped.  
- 🌐 **eShopLegacyMVC, project and configuration:**  
  - 🧾 SDK-style `Microsoft.NET.Sdk.Web` project. Deleted `packages.config`, `Web*.config`, `Views/Web.config`, `ApplicationInsights.config`, `Global.asax(.cs)` and `App_Start/*`.  
  - ⚙️ `appSettings` and `connectionStrings` moved to `appsettings.json`. `launchSettings.json` keeps the original port 52429.  
- 🚦 **eShopLegacyMVC, `Program.cs`:**  
  - Autofac runs through `AutofacServiceProviderFactory` with the existing `ApplicationModule`.  
  - `AddDbContext` registers the EF Core context.  
  - Session middleware replaces `Session_Start`, and request localization fixes the culture to en-US.  
  - Error handling goes through `UseExceptionHandler` and the new `ErrorController`.  
  - Static files are served with `MapStaticAssets`.  
- 🗄️ **eShopLegacyMVC, EF6 → EF Core:**  
  - The model uses `ModelBuilder` / `EntityTypeBuilder`.  
  - `Price` gets an explicit `HasPrecision(18,2)`, matching the old EF6 default.  
  - Ids assigned from SQL sequences are `ValueGeneratedNever()`.  
  - Raw SQL calls became `SqlQueryRaw` / `ExecuteSqlRaw`, using constant queries.  
  - `EnsureCreated()` replaces the `CreateDatabaseIfNotExists` initializer.  
- 🎮 **eShopLegacyMVC, controllers:**  
  - Ported from `System.Web.Mvc` / `System.Web.Http` to `Microsoft.AspNetCore.Mvc` (`BadRequest()`, `NotFound()`, `[Bind(...)]`, `Request.Scheme`).  
  - `IWebHostEnvironment` replaces `Server.MapPath` and `HostingEnvironment`.  
  - The Web API controllers are now `ControllerBase` classes with attribute routes. JSON output keeps PascalCase names.  
- 🎨 **eShopLegacyMVC, views:**  
  - Added `_ViewImports.cshtml`.  
  - Replaced `Styles/Scripts.Render` with `<link>` / `<script>` tags using `asp-append-version`.  
  - `Html.Partial` became `PartialAsync`, and `ActionLink` calls use named arguments so the CSS class is not put into the URL.  
  - Asset paths now match the real file-name case, so they work on Linux.  
- 📝 **eShopLegacyMVC, logging:** log4net moved from 2.0.10 to 3.6.0 (no known vulnerabilities). `log4Net.xml` is now copied to the output folder.  
- 🌐 **eShopPorted:**  
  - `WebHost` became `Host` plus `ConfigureContainer`, replacing the `IServiceProvider ConfigureServices` pattern that ASP.NET Core no longer supports.  
  - `AddMvc/UseMvc` became `AddControllersWithViews` plus endpoint routing.  
  - `PicController` was ported off `System.Web.Mvc`.  
  - The `app.config` server GC setting became `<ServerGarbageCollection>`.  
  - Unused packages were dropped: `Autofac.Mvc5`, `WebGrease`, `Antlr4`, `Newtonsoft.Json` and `Microsoft.CSharp`.  
- 🧩 **Solution:** all project-type GUIDs in `eShopLegacyMVC.sln` were updated to the SDK-style type.  
  
## 5. ⏱️ Time Savings Estimate  
  
| Work item | Manual estimate |  
| --- | --- |  
| 🧾 Project conversion and package triage (3 projects, about 40 legacy packages) | 3–4 h |  
| 🧭 Global.asax / Web.config → Program.cs and appsettings (DI, session, routing, errors, culture) | 4–6 h |  
| 🗄️ EF6 → EF Core (context, initializer, HiLo raw SQL, identity and precision differences) | 4–6 h |  
| 🎮 MVC and Web API controllers plus Razor views | 3–5 h |  
| 🔐 BinaryFormatter multi-target fix, eShopPorted 2.2 → 10 hosting, warning cleanup, documentation | 3–4 h |  
| **Total** | **≈ 17–25 engineer-hours (2–3 days)** |  
  
- ⚡ **Automated run:** about 12 minutes.  
- 💰 **Estimated saving:** about 95% of the hands-on effort. Human review and runtime validation (Section 6) are still needed.  
  
## 6. ✅ Next Steps  
  
- 🔬 **Validation:**  
  - 🖥️ Run both web apps against a real SQL Server and smoke-test the catalog pages (list, details, create, edit, delete), images at `items/{id}/pic`, `api/brands` and `api/files`.  
  - 🗄️ On a fresh database, check that `EnsureCreated` and seeding create the HiLo sequences and the seed data. With `UseCustomizationData=true`, check the CSV and zip import too.  
  - 🔁 Check the session footer (machine name and start time), en-US price formatting and the `/Error` page outside Development.  
  - 🧪 Add an automated test project (xUnit plus `WebApplicationFactory`). The solution currently has no tests.  
  - 📡 Confirm that every consumer of `api/files` can read the new JSON payload.  
- 🛠️ **Improvements:**  
  - 📝 Move from log4net to `Microsoft.Extensions.Logging`, for example with Serilog file sinks.  
  - 🎨 Add a front-end bundler such as esbuild if minified bundles are needed.  
  - 📈 Reintroduce telemetry if needed, with Application Insights for ASP.NET Core or Azure Monitor OpenTelemetry.  
  - 🔑 Set connection strings per environment through environment variables or secrets. The current one is Windows-only LocalDB, and Microsoft.Data.SqlClient encrypts connections by default.  
  - 🧱 Adopt EF Core migrations for future schema changes instead of `EnsureCreated`.  
  - 🐞 Fix four bugs that predate this upgrade in `eShopPorted`:  
    - It has no `_ViewImports.cshtml`.  
    - Its layout uses lowercase `~/images/` paths.  
    - `PicController` builds picture paths from an empty folder name.  
    - Some `ActionLink` calls bind to the wrong overload.  
  - 🐳 Add a Dockerfile on the `mcr.microsoft.com/dotnet/aspnet:10.0` image if the apps will be containerized. None exists today.

## Verification results

Copied from this iteration's report.json, progress.json and runtime-validation.log after the final build. This section is not written by the AI.

- ⏭️ Initial build of the original code: SKIPPED (The solution contains .NET Framework projects, which build and run their tests only on Windows and cannot be built in the Linux upgrade container, so the original code was not built or tested before the upgrade.)
- 🛠️ Post-upgrade verification build: SUCCESS
- 🧪 Automated tests: none discovered or run (compilation only)
- ⏱️ Transformation duration: 14 minute(s)
- ⏳ Estimated time saved: 0 minute(s)

## Kiro credit usage

💳 Kiro CLI credits used: 45.36  
Includes 0.77 for job setup (startup smoke test and knowledge-base indexing).  

## Codebase index refresh

- Outcome: Index current
- Reason: Index current at 63bc9ec4414d7e281dc9f9d7bdcf70030950457d.
- Previously indexed commit: 63bc9ec4414d7e281dc9f9d7bdcf70030950457d
- Source commit at transformation start: 63bc9ec4414d7e281dc9f9d7bdcf70030950457d
- Duration: 0.0s

## MCP servers

- 🔌 MCP servers: Microsoft Learn 0 calls; Context7 0 calls
