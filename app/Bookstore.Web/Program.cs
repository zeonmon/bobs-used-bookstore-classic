using BobsBookstoreClassic.Data;
using Bookstore.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NLog;
using NLog.Web;
using System.IO;
using System.Threading.Tasks;

// Initialize NLog early for startup logging
var logger = LogManager.Setup().LoadConfigurationFromAppSettings().GetCurrentClassLogger();

try
{
    var builder = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder(args);

    // Initialize the static BookstoreConfiguration from IConfiguration
    BookstoreConfiguration.Initialize(builder.Configuration);

    // Configure NLog as logging provider
    builder.Logging.ClearProviders();
    builder.Host.UseNLog();

    // Register MVC with global Authorize filter (all endpoints require auth unless [AllowAnonymous])
    builder.Services.AddControllersWithViews(options =>
    {
        var policy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
        options.Filters.Add(new AuthorizeFilter(policy));
    });

    // Configure application services (DI, DB, file services, image validation)
    DependencyInjectionSetup.ConfigureServices(builder.Services, builder.Environment);

    // Configure authentication (local cookie or AWS Cognito OpenIdConnect)
    AuthenticationConfig.ConfigureAuthentication(builder.Services);

    // Register LoggingSetup (NLog targets are configured for NLog provider)
    LoggingSetup.ConfigureLogging();

    var app = builder.Build();

    // Load AWS SSM parameters into BookstoreConfiguration if using AWS services
    await ConfigurationSetup.ConfigureConfigurationAsync();

    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/Home/Error");
    }

    // Serve static files from wwwroot (if present)
    app.UseStaticFiles();

    // Serve static files from Content/ folder at /Content path
    var contentPath = Path.Combine(builder.Environment.ContentRootPath, "Content");
    if (Directory.Exists(contentPath))
    {
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(contentPath),
            RequestPath = "/Content"
        });
    }

    // Serve static files from Scripts/ folder at /Scripts path
    var scriptsPath = Path.Combine(builder.Environment.ContentRootPath, "Scripts");
    if (Directory.Exists(scriptsPath))
    {
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(scriptsPath),
            RequestPath = "/Scripts"
        });
    }

    app.UseRouting();

    app.UseAuthentication();

    // Use LocalAuthenticationMiddleware only when not using AWS auth
    if (BookstoreConfiguration.GetSetting("Services/Authentication") != "aws")
    {
        app.UseMiddleware<Bookstore.Web.Helpers.LocalAuthenticationMiddleware>();
    }

    app.UseAuthorization();

    // Area route must come before the default route
    app.MapControllerRoute(
        name: "areas",
        pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

    app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}");

    // Ensure database is created and seeded on startup
    using (var scope = app.Services.CreateScope())
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<Bookstore.Data.ApplicationDbContext>();
        dbContext.Database.EnsureCreated();
    }

    await app.RunAsync();
}
catch (System.Exception ex)
{
    logger.Error(ex, "Application stopped due to an exception during startup.");
    throw;
}
finally
{
    LogManager.Shutdown();
}
