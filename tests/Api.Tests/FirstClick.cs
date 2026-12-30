using Hourmark.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Hourmark.Api.Tests;

/// <summary>
/// Plays the first of two clicks: saves the same thing on another connection, after the API has checked it but
/// before the API saves it.
/// </summary>
public class FirstClick : SaveChangesInterceptor
{
    private readonly Type _entity;

    private FirstClick(Type entity) => _entity = entity;

    public static HttpClient CreateClient<TEntity>(ApiFixture api) => api
        .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.ConfigureDbContext<HourmarkDbContext>(options =>
                options.AddInterceptors(new FirstClick(typeof(TEntity))))))
        .CreateClient();

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        DbContext second = eventData.Context!;
        object? added = second.ChangeTracker.Entries()
            .SingleOrDefault(entry => entry.State == EntityState.Added && entry.Metadata.ClrType == _entity)
            ?.CurrentValues.ToObject();
        if (added is null)
        {
            return result;
        }

        if (added is IdentityUser user)
        {
            user.Id = Guid.NewGuid().ToString();
        }

        DbContextOptions<HourmarkDbContext> options = new DbContextOptionsBuilder<HourmarkDbContext>()
            .UseSqlServer(second.Database.GetConnectionString()).Options;
        await using HourmarkDbContext first = new(options);
        first.Add(added);
        await first.SaveChangesAsync(cancellationToken);
        return result;
    }
}
