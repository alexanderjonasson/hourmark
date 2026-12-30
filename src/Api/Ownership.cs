using System.Security.Claims;
using Hourmark.Api.Data;

namespace Hourmark.Api;

public static class Ownership
{
    public static string GetUserId(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("The endpoint is missing RequireAuthorization.");

    public static IQueryable<Machine> OwnedBy(this IQueryable<Machine> machines, ClaimsPrincipal user)
    {
        string userId = user.GetUserId();
        return machines.Where(machine => machine.OwnerId == userId);
    }

    /// <summary>The user's own machines and those the user drives. For reading, and for entering hours.</summary>
    public static IQueryable<Machine> MachinesVisibleTo(this HourmarkDbContext db, ClaimsPrincipal user)
    {
        string userId = user.GetUserId();
        return db.Machines.Where(machine => machine.OwnerId == userId
            || db.Drivers.Any(driver => driver.OwnerId == machine.OwnerId && driver.DriverId == userId));
    }
}
