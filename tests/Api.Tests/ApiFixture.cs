using System.Net.Http.Json;
using Hourmark.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hourmark.Api.Tests;

/// <summary>Runs the real API against its own database on the SQL Server from docker-compose.yml.</summary>
public class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string TestDatabase =
        "Server=127.0.0.1,1433;Database=HourmarkTests;User Id=sa;Password=Hourmark-local-1;TrustServerCertificate=True";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Hourmark", TestDatabase);
        // All tests come from the same address and would otherwise stop each other.
        builder.UseSetting("AccountRequestsPerMinute", "10000");
        builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(new FixedTime()));
    }

    public async Task InitializeAsync()
    {
        using IServiceScope scope = Services.CreateScope();
        HourmarkDbContext db = scope.ServiceProvider.GetRequiredService<HourmarkDbContext>();
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }

    /// <summary>A browser of its own, signed in to a new account.</summary>
    public Task<HttpClient> CreateSignedInClientAsync() => SignInNewUserAsync(CreateClient());

    public static async Task<HttpClient> SignInNewUserAsync(HttpClient client)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/account/register", new { email = NewEmail(), password = Password });
        response.EnsureSuccessStatusCode();
        return client;
    }

    public const string Password = "correct horse battery";

    public static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    Task IAsyncLifetime.DisposeAsync() => Task.CompletedTask;

    // Half past midnight on 30 December in Sweden, but still 29 December in UTC.
    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 29, 23, 30, 0, TimeSpan.Zero);
    }
}

[CollectionDefinition("Api")]
public class ApiCollection : ICollectionFixture<ApiFixture>;
