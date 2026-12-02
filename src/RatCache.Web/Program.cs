using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using RatCache.Web.Components;
using RatCache.Web.Controllers;
using RatCache.Web.Data;
using RatCache.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// ---- Services ----
// Blazor pages. Pages render on the server as plain HTML by default.
// Add @rendermode InteractiveServer to a page only if it needs live interactivity.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// API controllers (Controllers/). The CLI calls these over HTTP; Blazor pages call Services/ directly.
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ApiErrors.FromModelState); // NFR-4.1 error shape

// OpenAPI description of the API, served at /openapi/v1.json in Development.
builder.Services.AddOpenApi();

// SQLite database. Connection string lives in appsettings.json.
builder.Services.AddDbContext<RatCacheDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));

// Register your own services (Services/) here, e.g.:
// builder.Services.AddScoped<IPasteService, PasteService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<PasswordHasher>();          // NFR-2.1
builder.Services.AddSingleton<PasteEncryption>();         // NFR-1.2 (needs RatCache:EncryptionKey)
builder.Services.AddScoped<AccountService>();             // FR-1.1 – 1.6
builder.Services.AddScoped<ApiTokenService>();            // FR-1.8
builder.Services.AddHostedService<ExpiredPasteCleaner>(); // FR-3.5: delete expired pastes
builder.Services.AddScoped<PasteService>();               // FR-2.x

// The web paste form posts content as one form field. The default 4 MB field limit is below the
// 5 MB registered paste cap (NFR-3.1); PasteService still enforces the real limit.
builder.Services.Configure<FormOptions>(o => o.ValueLengthLimit = PasteService.RegisteredMaxBytes + 1024 * 1024);

// NFR-3.6: 10 anonymous pastes per minute per IP (Services/AnonymousPasteRateLimit.cs).
builder.Services.AddAnonymousPasteRateLimit();

// Behind the reverse proxy (Caddy/nginx on the same server) the app only sees the proxy's address.
// Trust X-Forwarded-For/-Proto from the proxy so the rate limiter sees the real client IP and
// redirects use https. Only loopback proxies are trusted by default; if the proxy is on another
// machine, add its address to KnownProxies/KnownNetworks here. Never trust these headers from anyone.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);

// Sign-in: session cookie for the web, Bearer API token for the CLI (Services/AuthenticationSetup.cs).
builder.Services.AddRatCacheAuth();

var app = builder.Build();

// Fail at startup, not on the first paste, if the encryption key is missing or invalid.
_ = app.Services.GetRequiredService<PasteEncryption>();

// Apply any pending EF Core migrations (creates ratcache.db on first run).
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<RatCacheDbContext>().Database.Migrate();

    // FR-7.1: RatCache:AdminUsernames lists who may delete any paste. Restart to change it.
    var adminNames = app.Configuration.GetSection("RatCache:AdminUsernames").Get<string[]>() ?? [];
    await scope.ServiceProvider.GetRequiredService<AccountService>().SyncAdminsAsync(adminNames);
}

// ---- HTTP pipeline ----
app.UseForwardedHeaders(); // first, so everything after sees the real client IP and scheme
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseMiddleware<RequestIdAndErrorMiddleware>();

// Show the NotFound page for unknown web URLs. API routes keep their own status codes.
app.UseWhen(
    ctx => !ctx.Request.Path.StartsWithSegments("/api") && !ctx.Request.Path.StartsWithSegments("/raw"),
    web => web.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true));

app.UseHttpsRedirection();
app.UseRouting(); // after the status-code pages above, so /not-found can be re-routed
app.UseRatCacheAuthentication(); // UseAuthentication + reject bad API tokens
app.UseAuthorization();
app.UseRateLimiter(); // NFR-3.6: after authentication, so signed-in users are not limited
app.UseAntiforgery();

app.MapStaticAssets();
app.MapControllers();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

// Lets the test project start the app in memory (WebApplicationFactory<Program>).
public partial class Program { }
