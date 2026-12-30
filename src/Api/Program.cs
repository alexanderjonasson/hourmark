using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Hourmark.Api;
using Hourmark.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

// The free Azure database sleeps when nobody uses it. The first question fails while it wakes up, so try again.
builder.Services.AddDbContext<HourmarkDbContext>(options =>
    options
        .UseSqlServer(builder.Configuration.GetConnectionString("Hourmark"), sql => sql.EnableRetryOnFailure())
        // Hours is part of the key of PlanDone. MeterChecks refuses more decimals than the column holds.
        .ConfigureWarnings(warnings => warnings.Ignore(SqlServerEventId.DecimalTypeKeyWarning)));

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.AddAuthorization();
builder.Services
    .AddIdentityCore<IdentityUser>(options =>
    {
        // Length protects better than demands for special characters.
        options.Password.RequiredLength = 10;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        // The user name is the email, which RegisterRequest checks. The default list refuses letters such as å.
        options.User.AllowedUserNameCharacters = "";
    })
    .AddEntityFrameworkStores<HourmarkDbContext>()
    .AddSignInManager();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    // Protects against CSRF: the browser never sends the cookie with a request that another site started.
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});

int accountRequestsPerMinute = builder.Configuration.GetValue("AccountRequestsPerMinute", 10);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AccountEndpoints.RateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = accountRequestsPerMinute,
            Window = TimeSpan.FromMinutes(1),
        }));
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddHealthChecks();
// In Development a malformed body would otherwise throw and answer 500 instead of 400.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
// The React app, built from web/ into wwwroot. Files in assets get a new name when they change and can be kept for ever.
// index.html must be asked for each time, otherwise it points at files that the last deploy removed.
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = file => file.Context.Response.Headers.CacheControl =
        file.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "no-cache",
});
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Does not ask the database: every question would wake it and use up the free time on Azure.
app.MapHealthChecks("/health");

// Everything under /api needs sign-in, except what says AllowAnonymous.
RouteGroupBuilder api = app.MapGroup("/api").RequireAuthorization();
api.MapAccount();
api.MapTestAccounts();
api.MapMachines();
api.MapReadings();
api.MapPlans();
api.MapDrivers();
api.MapDemo();

app.Run();
