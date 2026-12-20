using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PetKoYan.Data;
using PetKoYan.Models;
using PetKoYan.Services;
using PetKoYan.Services.Contracts;

// ============================================================================
// PetKo'Yan! — ASP.NET Core MVC Entry Point (Program.cs)
// ============================================================================
// This file configures:
//   1. Dependency Injection (DI): MVC Controllers + Views, SQLite Database,
//      Cookie Authentication, and Business Logic Services.
//   2. Database Initialization: Creates petkoyan.db and migrates legacy data
//      from data.json on first run.
//   3. HTTP Middleware Pipeline: HTTPS, static files, routing, auth, and
//      conventional MVC routes ({controller=Home}/{action=Index}/{id?}).
// ============================================================================

var builder = WebApplication.CreateBuilder(args);

// ----------------------------------------------------------------------------
// 1. Register MVC (Models, Views, Controllers)
// ----------------------------------------------------------------------------
builder.Services.AddControllersWithViews();

// ----------------------------------------------------------------------------
// 2. Register Database Context (EF Core + SQLite)
// ----------------------------------------------------------------------------
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                       ?? "Data Source=petkoyan.db";
builder.Services.AddDbContext<PetKoYanDbContext>(options =>
    options.UseSqlite(connectionString));

// ----------------------------------------------------------------------------
// 3. Register Cookie Authentication
// ----------------------------------------------------------------------------
// When a user logs in through AuthController, ASP.NET Core writes an encrypted
// auth cookie containing their UserId, Username, OwnerName, and Role (User/Admin).
// This keeps users logged in across browser refreshes and protects [Authorize] actions.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth";
        options.LogoutPath = "/Auth/Logout";
        options.AccessDeniedPath = "/Directory";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.Name = "PetKoYan.Auth";
    });

builder.Services.AddAuthorization();

// ----------------------------------------------------------------------------
// 4. Register Application Services (Business Logic Layer)
// ----------------------------------------------------------------------------
// Controllers stay thin and readable by delegating all database queries,
// password hashing, file uploads, and geocoding to these services.
builder.Services.AddSingleton<IPasswordHasher<UserAccount>, PasswordHasher<UserAccount>>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IMediaUploadService, MediaUploadService>();
builder.Services.AddScoped<IPetPassportService, PetPassportService>();
builder.Services.AddScoped<ISupplyService, SupplyService>();
builder.Services.AddScoped<IPlaceDirectoryService, PlaceDirectoryService>();
builder.Services.AddScoped<ISearchService, SearchService>();
builder.Services.AddScoped<IPlaydateService, PlaydateService>();
builder.Services.AddScoped<IForumService, ForumService>();

// Typed HttpClient for OpenStreetMap Nominatim address-to-coordinates lookup
builder.Services.AddHttpClient<IGeocodingService, GeocodingService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("PetKoYanApp/1.0");
});

var app = builder.Build();

// ----------------------------------------------------------------------------
// 5. Initialize SQLite Database & Seed Legacy data.json (One-Time Import)
// ----------------------------------------------------------------------------
await DbInitializer.InitializeAsync(app.Services, app.Environment.ContentRootPath);

// ----------------------------------------------------------------------------
// 6. Configure the HTTP Request Pipeline (Order Matters!)
// ----------------------------------------------------------------------------
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();      // Serves CSS, JS, images, and /uploads/* from wwwroot/

app.UseRouting();          // Matches incoming URLs to MVC Controller actions
app.UseAuthentication();   // Reads the encrypted login cookie into HttpContext.User
app.UseAuthorization();    // Enforces [Authorize] and [Authorize(Roles = "...")]

// Conventional MVC route:
//   /               -> HomeController.Index()
//   /Auth           -> AuthController.Index()
//   /Dashboard      -> DashboardController.Index()
//   /Passport       -> PassportController.Index()
//   /Supplies       -> SuppliesController.Index()
//   /Directory      -> DirectoryController.Index()
//   /Account        -> AccountController.Index()
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
