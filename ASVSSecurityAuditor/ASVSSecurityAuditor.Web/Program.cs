using ASVSSecurityAuditor.Core.Interfaces;
using ASVSSecurityAuditor.Web.Data;
using ASVSSecurityAuditor.Web.Repositories;
using ASVSSecurityAuditor.Web.Services;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;
using System.Globalization;

var builder = WebApplication.CreateBuilder(args);
const string AdminRoleName = "Admin";
const string DefaultAdminEmail = "admin@asvs.local";
const string DefaultAdminPassword = "Admin@123";

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("La chaîne de connexion 'DefaultConnection' est introuvable.");
var databaseProvider = builder.Configuration["DatabaseProvider"] ?? "SqlServer";
builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    if (databaseProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
    {
        options.UseSqlite(connectionString);
    }
    else
    {
        options.UseSqlServer(connectionString);
    }
});
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequiredLength = 8;
}).AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.SlidingExpiration = true;
});

builder.Services.AddControllersWithViews();
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "DataProtectionKeys")));
builder.Services.AddHttpClient<IAIExplanationService, GeminiExplanationService>();

builder.Services.AddScoped<IASVSRepository, ASVSRepository>();
builder.Services.AddScoped<IAssessmentRepository, AssessmentRepository>();
builder.Services.AddScoped<IImportService, ImportService>();
builder.Services.AddScoped<IAssessmentService, AssessmentService>();
builder.Services.AddScoped<ICodeSecurityScannerService, CodeSecurityScannerService>();
builder.Services.AddScoped<ICodeScanReportStore, CodeScanReportStore>();

builder.Services.AddRazorPages();
builder.Services.AddHealthChecks();

var app = builder.Build();

var frenchCulture = new CultureInfo("fr-FR");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(frenchCulture),
    SupportedCultures = new[] { frenchCulture },
    SupportedUICultures = new[] { frenchCulture }
});

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers.TryAdd("X-Content-Type-Options", "nosniff");
    headers.TryAdd("X-Frame-Options", "DENY");
    headers.TryAdd("Referrer-Policy", "no-referrer");
    headers.TryAdd("Permissions-Policy", "camera=(), microphone=(), geolocation=()");
    headers.TryAdd("Content-Security-Policy", "default-src 'self'; script-src 'self' https://cdn.jsdelivr.net 'unsafe-inline'; style-src 'self' https://cdn.jsdelivr.net 'unsafe-inline'; font-src 'self' https://cdn.jsdelivr.net data:; img-src 'self' data:; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'");
    await next();
});

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapHealthChecks("/health").AllowAnonymous();
app.MapRazorPages();

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await context.Database.EnsureCreatedAsync();

    await EnsureDefaultAdminOnFirstLaunchAsync(scope.ServiceProvider, app.Logger, AdminRoleName, DefaultAdminEmail, DefaultAdminPassword);

    var asvsRepo = scope.ServiceProvider.GetRequiredService<IASVSRepository>();
    var count = await asvsRepo.GetRequirementCountAsync();
    if (count == 0)
    {
        var importService = scope.ServiceProvider.GetRequiredService<IImportService>();
        var csvPath = Path.Combine(app.Environment.WebRootPath, "data", "asvs-checklist.csv");
        var xlsxPath = Path.Combine(app.Environment.WebRootPath, "data", "ASVS 4.0 Checklist.xlsx");
        if (File.Exists(csvPath))
        {
            using var stream = File.OpenRead(csvPath);
            await importService.ImportFromCsvAsync(stream);
        }
        else if (File.Exists(xlsxPath))
        {
            using var stream = File.OpenRead(xlsxPath);
            await importService.ImportFromXlsxAsync(stream);
        }
    }
}

app.Run();

static async Task EnsureDefaultAdminOnFirstLaunchAsync(IServiceProvider services, ILogger logger, string adminRoleName, string adminEmail, string adminPassword)
{
    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
    if (!await roleManager.RoleExistsAsync(adminRoleName))
    {
        var roleResult = await roleManager.CreateAsync(new IdentityRole(adminRoleName));
        if (!roleResult.Succeeded)
        {
            logger.LogError("Impossible de créer le rôle Admin : {Errors}", string.Join(", ", roleResult.Errors.Select(e => e.Description)));
            return;
        }
    }

    var userManager = services.GetRequiredService<UserManager<IdentityUser>>();
    if (!await userManager.Users.AnyAsync())
    {
        var adminUser = new IdentityUser { UserName = adminEmail, Email = adminEmail, EmailConfirmed = true };
        var createResult = await userManager.CreateAsync(adminUser, adminPassword);
        if (!createResult.Succeeded)
        {
            logger.LogError("Impossible de créer le compte administrateur par défaut {Email} : {Errors}", adminEmail, string.Join(", ", createResult.Errors.Select(e => e.Description)));
            return;
        }

        var roleResult = await userManager.AddToRoleAsync(adminUser, adminRoleName);
        if (!roleResult.Succeeded)
        {
            logger.LogError("Impossible d'attribuer le rôle Admin à {Email} : {Errors}", adminEmail, string.Join(", ", roleResult.Errors.Select(e => e.Description)));
        }
    }
}
