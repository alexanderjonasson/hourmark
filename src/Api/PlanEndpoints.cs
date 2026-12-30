using System.Security.Claims;
using Hourmark.Api.Data;
using Hourmark.Domain;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Hourmark.Api;

public static class PlanEndpoints
{
    public static void MapPlans(this RouteGroupBuilder api)
    {
        api.MapGet("/services", ListServices).WithTags("Services");

        RouteGroupBuilder plans = api.MapGroup("/machines/{machineId:int}/plans").WithTags("Plans");
        plans.MapPost("/", CreatePlan);
        plans.MapDelete("/{planId:int}", DeletePlan);
        plans.MapPost("/{planId:int}/done", MarkAsDone);
        plans.MapDelete("/{planId:int}/done/latest", DeleteLatestDone);
    }

    /// <summary>The start page: every plan on every machine the user owns, most urgent first.</summary>
    private static async Task<Ok<List<ServiceResponse>>> ListServices(
        ClaimsPrincipal user, HourmarkDbContext db, TimeProvider time, CancellationToken cancellationToken)
    {
        // Split query: one question per table however many machines there are, and no reading is sent once per plan.
        // shortcut: reads every reading, fetch only the ones the calculation uses when machines have years of daily readings
        var machines = await db.Machines
            .OwnedBy(user)
            .Where(machine => machine.Plans.Count > 0)
            .OrderBy(machine => machine.Id)
            .Select(machine => new
            {
                machine.Id,
                machine.Name,
                Readings = machine.Readings.Select(reading => new Reading(reading.Date, reading.Hours)).ToList(),
                Plans = machine.Plans.Select(plan => new
                {
                    plan.Id,
                    plan.Name,
                    plan.IntervalHours,
                    plan.IntervalMonths,
                    Done = plan.Done.Select(done => new ServiceDone(done.Date, done.Hours)).ToList(),
                }).ToList(),
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);
        DateOnly today = time.SwedishToday();

        return TypedResults.Ok(machines
            .SelectMany(machine => machine.Plans, (machine, plan) =>
            {
                ServiceForecast forecast = ServiceCalculator.Calculate(
                    new ServicePlan(plan.Name, plan.IntervalHours, plan.IntervalMonths), machine.Readings, plan.Done, today);
                return new ServiceResponse(
                    machine.Id,
                    machine.Name,
                    plan.Id,
                    plan.Name,
                    plan.IntervalHours,
                    plan.IntervalMonths,
                    plan.Done.MaxBy(done => (done.Date, done.Hours)),
                    forecast);
            })
            .OrderByDescending(service => service.Forecast.Status)
            .ThenBy(service => service.Forecast.DueDate)
            .ThenBy(service => service.MachineName)
            .ThenBy(service => service.PlanName)
            .ToList());
    }

    private static async Task<Results<Created<PlanResponse>, NotFound, ProblemHttpResult>> CreatePlan(
        int machineId,
        CreatePlanRequest request,
        ClaimsPrincipal user,
        HourmarkDbContext db,
        CancellationToken cancellationToken)
    {
        if (!await db.Machines.OwnedBy(user).AnyAsync(machine => machine.Id == machineId, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        if (request.IntervalHours is null && request.IntervalMonths is null)
        {
            return Refuse("Enter an interval in hours, in months, or both.");
        }

        MachinePlan plan = new()
        {
            MachineId = machineId,
            Name = request.Name.Trim(),
            IntervalHours = request.IntervalHours,
            IntervalMonths = request.IntervalMonths,
        };
        db.Plans.Add(plan);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicateKey())
        {
            return Refuse("The machine already has a plan with this name.");
        }

        return TypedResults.Created(
            "/api/services", new PlanResponse(plan.Id, plan.Name, plan.IntervalHours, plan.IntervalMonths));
    }

    private static async Task<Results<NoContent, NotFound>> DeletePlan(
        int machineId, int planId, ClaimsPrincipal user, HourmarkDbContext db, CancellationToken cancellationToken)
    {
        int deleted = await db.OwnedPlan(user, machineId, planId).ExecuteDeleteAsync(cancellationToken);

        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> MarkAsDone(
        int machineId,
        int planId,
        MarkAsDoneRequest request,
        ClaimsPrincipal user,
        HourmarkDbContext db,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (!await db.OwnedPlan(user, machineId, planId).AnyAsync(cancellationToken))
        {
            return TypedResults.NotFound();
        }

        string? error = await db.FindServiceErrorAsync(
            machineId, new Reading(request.Date, request.Hours), time.SwedishToday(), cancellationToken);
        if (error is not null)
        {
            return Refuse(error);
        }

        db.Add(new PlanDone { PlanId = planId, Date = request.Date, Hours = request.Hours });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicateKey())
        {
            // A double click: the service is already saved, which is what the user asked for.
        }

        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound>> DeleteLatestDone(
        int machineId, int planId, ClaimsPrincipal user, HourmarkDbContext db, CancellationToken cancellationToken)
    {
        int deleted = await db.OwnedPlan(user, machineId, planId)
            .SelectMany(plan => plan.Done)
            .OrderByDescending(done => done.Date)
            .ThenByDescending(done => done.Hours)
            .Take(1)
            .ExecuteDeleteAsync(cancellationToken);

        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    // Someone else's plan is treated as one that does not exist.
    private static IQueryable<MachinePlan> OwnedPlan(
        this HourmarkDbContext db, ClaimsPrincipal user, int machineId, int planId) =>
        db.Machines
            .OwnedBy(user)
            .Where(machine => machine.Id == machineId)
            .SelectMany(machine => machine.Plans)
            .Where(plan => plan.Id == planId);

    private static ProblemHttpResult Refuse(string error) =>
        TypedResults.Problem(error, statusCode: StatusCodes.Status400BadRequest);
}
