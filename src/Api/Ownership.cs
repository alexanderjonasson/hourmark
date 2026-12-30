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
}
