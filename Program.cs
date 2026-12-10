using System.Globalization;
using ChicksNDrip.Data;
using ChicksNDrip.Helpers;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Supabase.Extensions.DependencyInjection;

// Dot decimal separator and ISO dates everywhere, regardless of the server's locale.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

var builder = WebApplication.CreateBuilder(args);

// MVC. Every POST is anti-forgery protected; the POS sends the token in the X-CSRF-Token header.
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-Token");

// Database: PostgreSQL when DATABASE_URL is set (Render), otherwise SQLite for local runs.
var (dbProvider, dbConnection) = DbSetup.Resolve(builder.Configuration);
if (dbProvider == DbSetup.Sqlite)
{
    var dataSource = new SqliteConnectionStringBuilder(dbConnection).DataSource;
    var folder = Path.GetDirectoryName(Path.GetFullPath(dataSource));
    if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
}
builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (dbProvider == DbSetup.Postgres) options.UseNpgsql(dbConnection);
    else options.UseSqlite(dbConnection);
});

builder.Services.AddSingleton<UploadPaths>();

// Register Supabase client if Url and Key are configured.
var supabaseUrl = builder.Configuration["Supabase:Url"];
var supabaseKey = builder.Configuration["Supabase:Key"];
if (!string.IsNullOrWhiteSpace(supabaseUrl) && !string.IsNullOrWhiteSpace(supabaseKey))
{
    builder.Services.AddSupabase(supabaseUrl, supabaseKey);
}

// Cookie login with Admin / Cashier roles.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Index";
        options.Cookie.Name = "cnd.auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(12);
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();

// Store data-protection keys in the database so sessions survive restarts and redeploys.
builder.Services.AddDataProtection()
    .SetApplicationName("ChicksNDrip")
    .PersistKeysToDbContext<AppDbContext>();

// Render terminates HTTPS at its proxy and forwards plain HTTP to the container.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    DbInitializer.Initialize(db, app.Configuration, app.Logger);
}

app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/error");
}

app.UseStaticFiles();

// Uploaded product images are served from /uploads, wherever UPLOAD_PATH points.
var uploads = app.Services.GetRequiredService<UploadPaths>();
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploads.Root),
    RequestPath = "/uploads"
});

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/healthz", () => Results.Text("ok"));
app.Map("/error", () => Results.Problem("Something went wrong. Please go back and try again.", statusCode: 500));
app.MapControllerRoute(name: "default", pattern: "{controller=Account}/{action=Index}/{id?}");

app.Run();