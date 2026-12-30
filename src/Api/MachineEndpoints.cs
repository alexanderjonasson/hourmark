using Hourmark.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Hourmark.Api;

public static class MachineEndpoints
{
    public static void MapMachines(this WebApplication app)
    {
        RouteGroupBuilder machines = app.MapGroup("/api/machines").WithTags("Machines");
        machines.MapGet("/", ListMachines);
        machines.MapGet("/{id:int}", GetMachine);
        machines.MapPost("/", CreateMachine);
    }

    private static async Task<Ok<List<MachineResponse>>> ListMachines(
        HourmarkDbContext db, CancellationToken cancellationToken) =>
        TypedResults.Ok(await db.Machines
            .OrderBy(machine => machine.Name)
            .ThenBy(machine => machine.Id)
            .Select(machine => new MachineResponse(machine.Id, machine.Name, machine.Model, machine.SerialNumber))
            .ToListAsync(cancellationToken));

    private static async Task<Results<Ok<MachineResponse>, NotFound>> GetMachine(
        int id, HourmarkDbContext db, CancellationToken cancellationToken)
    {
        MachineResponse? found = await db.Machines
            .Where(machine => machine.Id == id)
            .Select(machine => new MachineResponse(machine.Id, machine.Name, machine.Model, machine.SerialNumber))
            .SingleOrDefaultAsync(cancellationToken);

        return found is null ? TypedResults.NotFound() : TypedResults.Ok(found);
    }

    private static async Task<Created<MachineResponse>> CreateMachine(
        CreateMachineRequest request, HourmarkDbContext db, CancellationToken cancellationToken)
    {
        Machine machine = new()
        {
            Name = request.Name.Trim(),
            Model = request.Model?.Trim(),
            SerialNumber = request.SerialNumber?.Trim(),
        };
        db.Machines.Add(machine);
        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Created(
            $"/api/machines/{machine.Id}",
            new MachineResponse(machine.Id, machine.Name, machine.Model, machine.SerialNumber));
    }
}
