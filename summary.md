# Migration Summary: .NET Framework 4.8 → .NET 10

## Result

**Build status:** ✅ Succeeded — 0 errors, 0 warnings (Release configuration)

All five projects target `net10.0`:
- `Bookstore.Common` → net10.0
- `Bookstore.Domain` → net10.0
- `Bookstore.Data` → net10.0
- `Bookstore.Web` → net10.0 (ASP.NET Core Web App)
- `Bookstore.Cdk` → net10.0 (was already net10.0)

---

## Changes Made

### Project Files

| Project | Before | After |
|---|---|---|
| `Bookstore.Web.csproj` | Old-style .NET Framework 4.8 Web Application | SDK-style `Microsoft.NET.Sdk.Web`, net10.0 |
| `Bookstore.Domain.csproj` | `netstandard2.0` | `net10.0` |
| `Bookstore.Data.csproj` | `netstandard2.0`, EntityFramework 6 | `net10.0`, EF Core 9.0 |
| `Bookstore.Common.csproj` | `netstandard2.0` | `net10.0` |
| `Bookstore.Cdk.csproj` | `net10.0`, CDK 2.188.0 | `net10.0`, CDK 2.266.0 (vulnerability fix) |

### Framework Migration (Bookstore.Web)

**Replaced OWIN with ASP.NET Core:**
- `Startup.cs` (OWIN) → `Program.cs` (ASP.NET Core host builder)
- `Global.asax.cs` excluded from compilation (logic moved to `Program.cs`)
- `App_Start/DependencyInjectionSetup.cs` — Autofac.Mvc5/OWIN → `IServiceCollection`
- `App_Start/AuthenticationSetup.cs` — OWIN OpenIdConnect → ASP.NET Core `AddAuthentication`/`AddOpenIdConnect`
- `App_Start/LoggingSetup.cs` — NLog direct configuration preserved; NLog.Web.AspNetCore added for ASP.NET Core integration
- `App_Start/ConfigurationSetup.cs` — Sync SSM calls → async, uses `BookstoreConfiguration.Initialize`
- `App_Start/RouteConfig.cs`, `BundleConfig.cs`, `FilterConfig.cs` — emptied (functionality in `Program.cs`)

**New files created:**
- `Program.cs` — Entry point: host builder, DI, auth, static files, routing, DB seeding
- `appsettings.json` / `appsettings.Development.json` — Replaces `Web.config` settings

### EF6 → EF Core (Bookstore.Data)

- `ApplicationDbContext` constructor: `string connectionString` → `DbContextOptions<ApplicationDbContext>`
- `DbModelBuilder` → `ModelBuilder`
- `HasRequired().WithMany().HasForeignKey().WillCascadeOnDelete(false)` → `HasOne().WithMany().HasForeignKey().OnDelete(DeleteBehavior.NoAction)`
- Removed `PluralizingTableNameConvention` removal (EF Core does not pluralize by default)
- `ShoppingCartItem.HasDatabaseGeneratedOption(Identity)` → `ValueGeneratedOnAdd()`
- `BookstoreDbInitializer` (EF6 `DropCreateDatabaseIfModelChanges`) → static helper with `HasData()` seeding in `OnModelCreating`
- `PaginatedList<T>`: `using System.Data.Entity` → `using Microsoft.EntityFrameworkCore`
- All Repositories: `using System.Data.Entity` → `using Microsoft.EntityFrameworkCore`; nested EF6 `.Include(x => x.OrderItems.Select(y => y.Book))` → `.Include(...).ThenInclude(...)` chains
- Removed stray `using Amazon.Auth.AccessControlPolicy;` from `OfferRepository`
- `Database.EnsureCreated()` called at startup in `Program.cs`

### Configuration (Bookstore.Data)

- `BookstoreConfiguration` — Removed `System.Configuration.ConfigurationManager`; added `Initialize(IConfiguration)` static method; static API (`GetSetting`, `GetConnectionString`) preserved for backward compatibility

### Helpers (Bookstore.Web)

| Helper | Change |
|---|---|
| `LocalAuthenticationMiddleware` | `OwinMiddleware` → `IMiddleware` (ASP.NET Core) |
| `HttpContextExtensions` | `HttpContextBase` → `HttpContext` (ASP.NET Core); cookie handling updated |
| `IOwinRequestExtensions` | `IOwinRequest` → `HttpRequest` |
| `MvcHelpers` | `HtmlHelper` → `IHtmlHelper` |
| `ControllerExtensions` | `System.Web.Mvc` → `Microsoft.AspNetCore.Mvc` |
| `ImageTypesAttribute` | `HttpPostedFileBase` → `IFormFile` |
| `MaxFileSizeAttribute` | `HttpPostedFileBase` → `IFormFile`; `ContentLength` → `Length` |

### Controllers

All controllers updated: `using System.Web.Mvc` → `using Microsoft.AspNetCore.Mvc`

- `AuthenticationController` — Added `[AllowAnonymous]`; `HttpCookie` operations → `Response.Cookies.Delete/Append`; `Request.Url` → `Request.Scheme`/`Request.Host`
- Admin area controllers — `[RouteArea("Admin")]` → `[Area("Admin")]`
- `AdminAreaRegistration.cs` — Emptied (area routing configured in `Program.cs`)

### Models & ViewModels

- `SelectListItem` namespace: `System.Web.Mvc` → `Microsoft.AspNetCore.Mvc.Rendering` (all affected ViewModels)
- `InventoryCreateUpdateViewModel` — `HttpPostedFileBase CoverImage` → `IFormFile CoverImage`
- `InventoryController` — `CoverImage?.InputStream` → `CoverImage?.OpenReadStream()`

### Views

- `Areas/Admin/Views/_ViewImports.cshtml` — Created (tag helpers for admin area)
- `Areas/Admin/Views/Inventory/CreateUpdate.cshtml` — File input changed to tag helper `<input asp-for="CoverImage" type="file" ...>`
- `Areas/Admin/Views/Orders/Index.cshtml` — `Html.EnumDropDownListFor` → `<select asp-for=... asp-items="Html.GetEnumSelectList<OrderStatus>()">` tag helper
- `Areas/Admin/Views/Offers/Index.cshtml` — Same pattern for `OfferStatus`
- `Areas/Admin/Views/Dashboard/Index.cshtml` — Added `@using Microsoft.AspNetCore.Routing` for `RouteValueDictionary`
- All views — `Html.Partial()`/`Html.RenderPartial()` → `<partial name="...">` tag helper (eliminates MVC1000 deadlock warnings)

### Package Updates

- `Magick.NET-Q8-AnyCPU`: 14.6.0 → 14.16.0 (security vulnerability mitigation)
- `Amazon.CDK.Lib`: 2.188.0 → 2.266.0 (vulnerability fix)
- `Constructs`: 10.4.2 → 10.5.0 (required by CDK.Lib 2.266.0)
- Removed `Microsoft.AspNetCore.Authentication.Cookies` (automatically included in ASP.NET Core SDK)
- Removed `Microsoft.CSharp` from `Bookstore.Domain` (automatically included in net10.0)

---

## Next Steps

The following items are noted for future review but do not block the build:

1. **Database migrations**: The app uses `EnsureCreated()` on startup (equivalent to the old EF6 `DropCreateDatabaseIfModelChanges` initializer). For production use, consider setting up proper EF Core migrations (`dotnet ef migrations add InitialCreate`) rather than relying on `EnsureCreated()`.

2. **Dockerfile updates**: The root `Dockerfile` still references `mcr.microsoft.com/dotnet/framework/sdk:4.8` (Windows containers). The `app/Bookstore.Web/Dockerfile` was already updated for .NET 8; it should be updated to use `mcr.microsoft.com/dotnet/aspnet:10.0` and `mcr.microsoft.com/dotnet/sdk:10.0` for .NET 10.

3. **Static files**: Static assets remain in `Content/` and `Scripts/` folders. These are served via additional `UseStaticFiles` middleware configured in `Program.cs`. Consider migrating to the standard `wwwroot/` folder structure.

4. **`ErrorController.Support()` view path**: The method references `~/Views/Shared/Error.cshtml` (corrected from the original `~/Views/Error/Index.cshtml` which doesn't exist).

5. **`Magick.NET-Q8-AnyCPU` 14.16.0**: Still has known vulnerabilities from the same CVE family as 14.6.0. Consider upgrading to the latest stable release when available.

6. **`Properties/AssemblyInfo.cs` files**: Legacy assembly info files exist in `Bookstore.Domain`, `Bookstore.Data`, and `Bookstore.Web`. These are safe with `<GenerateAssemblyInfo>false</GenerateAssemblyInfo>` but could be removed in a cleanup pass.
