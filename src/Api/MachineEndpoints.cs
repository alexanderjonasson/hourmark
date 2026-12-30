using System.Linq.Expressions;
using System.Security.Claims;
using Hourmark.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Hourmark.Api;

public static class MachineEndpoints
{
    private static Expression<Func<Machine, MachineResponse>> ToResponse(string userId) => machine => new MachineResponse(
        machine.Id,
        machine.Name,
        machine.Model,
        machine.SerialNumber,
        machine.Readings
            .OrderByDescending(reading => reading.Date)
            .Select(reading => new ReadingResponse(reading.Date, reading.Hours))
            .FirstOrDefault(),
        machine.OwnerId == userId);

    public static void MapMachines(this RouteGroupBuilder api)
    {
        RouteGroupBuilder machines = api.MapGroup("/machines").WithTags("Machines");
        machines.MapGet("/", ListMachines);
        machines.MapGet("/{id:int}", GetMachine);
        machines.MapPost("/", CreateMachine);
    }

    private static async Task<Ok<List<MachineResponse>>> ListMachines(
        ClaimsPrincipal user, HourmarkDbContext db, CancellationToken cancellationToken) =>
        TypedResults.Ok(await db.MachinesVisibleTo(user)
            .OrderBy(machine => machine.Name)
            .ThenBy(machine => machine.Id)
            .Select(ToResponse(user.GetUserId()))
            .ToListAsync(cancellationToken));

    private static async Task<Results<Ok<MachineResponse>, NotFound>> GetMachine(
        int id, ClaimsPrincipal user, HourmarkDbContext db, CancellationToken cancellationToken)
    {
        MachineResponse? found = await db.MachinesVisibleTo(user)
            .Where(machine => machine.Id == id)
            .Select(ToResponse(user.GetUserId()))
            .SingleOrDefaultAsync(cancellationToken);

        return found is null ? TypedResults.NotFound() : TypedResults.Ok(found);
    }

    private static async Task<Created<MachineResponse>> CreateMachine(
        CreateMachineRequest request, ClaimsPrincipal user, HourmarkDbContext db, CancellationToken cancellationToken)
    {
        Machine machine = new()
        {
            OwnerId = user.GetUserId(),
            Name = request.Name.Trim(),
            Model = request.Model?.Trim(),
            SerialNumber = request.SerialNumber?.Trim(),
        };
        db.Machines.Add(machine);
        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Created(
            $"/api/machines/{machine.Id}",
            new MachineResponse(machine.Id, machine.Name, machine.Model, machine.SerialNumber, LatestReading: null, IsOwner: true));
    }
}
