using Autofac;
using Autofac.Extensions.DependencyInjection;
using eShopLegacyMVC;
using eShopLegacyMVC.Models;
using eShopLegacyMVC.Models.Infrastructure;
using eShopLegacyMVC.Modules;
using log4net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.Globalization;

var builder = WebApplication.CreateBuilder(args);

var useMockData = builder.Configuration.GetValue<bool>("UseMockData");

// Autofac container (replaces Global.asax RegisterContainer)
builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory());
builder.Host.ConfigureContainer<ContainerBuilder>(container =>
    container.RegisterModule(new ApplicationModule(useMockData)));

builder.Services.AddDbContext<CatalogDBContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("CatalogDBContext")));

// MVC + former Web API controllers. Keep PascalCase JSON like Web API 2 / MVC 5 did.
builder.Services.AddControllersWithViews()
    .AddJsonOptions(options => options.JsonSerializerOptions.PropertyNamingPolicy = null);

builder.Services.AddHttpContextAccessor();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession();

var app = builder.Build();

var log = LogManager.GetLogger(typeof(Program));

if (!useMockData)
{
    // Replaces Database.SetInitializer<CatalogDBContext>(CatalogDBInitializer)
    using var scope = app.Services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<CatalogDBContext>();
    scope.ServiceProvider.GetRequiredService<CatalogDBInitializer>().InitializeDatabase(context);
}

if (!app.Environment.IsDevelopment())
{
    // Replaces the global HandleErrorAttribute filter
    app.UseExceptionHandler("/Error");
}

// Replaces <globalization culture="en-US" uiCulture="en-US" /> from Web.config
var culture = new CultureInfo("en-US");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(culture),
    SupportedCultures = new[] { culture },
    SupportedUICultures = new[] { culture }
});

// Replaces Application_BeginRequest
var httpContextAccessor = app.Services.GetRequiredService<IHttpContextAccessor>();
app.Use(async (context, next) =>
{
    LogicalThreadContext.Properties["activityid"] = new ActivityIdHelper();
    LogicalThreadContext.Properties["requestinfo"] = new WebRequestInfo(httpContextAccessor);
    log.Debug("WebApplication_BeginRequest");
    await next(context);
});

app.UseRouting();
app.UseSession();

// Replaces Session_Start: track the machine name and the start time inside the current session
app.Use(async (context, next) =>
{
    await context.Session.LoadAsync();
    if (context.Session.GetString(SessionKeys.MachineName) == null)
    {
        context.Session.SetString(SessionKeys.MachineName, Environment.MachineName);
        context.Session.SetString(SessionKeys.SessionStartTime, DateTime.Now.ToString(CultureInfo.CurrentCulture));
    }
    await next(context);
});

app.MapStaticAssets();
app.MapControllerRoute(
    name: "Default",
    pattern: "{controller=Catalog}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
