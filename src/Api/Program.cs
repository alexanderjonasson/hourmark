using Hourmark.Api;
using Hourmark.Api.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<HourmarkDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Hourmark")));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
// In Development a malformed body would otherwise throw and answer 500 instead of 400.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    // Everyone could read and change everything, so these stay closed in production until sign-in exists (step 4).
    app.MapMachines();
    app.MapReadings();
}

// Does not ask the database: every question would wake it and use up the free time on Azure.
app.MapHealthChecks("/health");

app.Run();
