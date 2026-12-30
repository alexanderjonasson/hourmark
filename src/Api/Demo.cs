using Hourmark.Api.Data;
using Hourmark.Domain;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Hourmark.Api;

/// <summary>
/// Made-up machines for visitors without an account. The answers look like the real ones and use the same calculation,
/// but the data is written here. So nobody can change it, and the demo works while the free database sleeps.
/// </summary>
public static class Demo
{
    private sealed record DemoMachine(
        int Id, string Name, string Model, string SerialNumber, List<Reading> Readings, List<DemoPlan> Plans);

    private sealed record DemoPlan(int Id, string Name, int? IntervalHours, int? IntervalMonths, ServiceDone LastDone);

    public static void MapDemo(this RouteGroupBuilder api)
    {
        RouteGroupBuilder demo = api.MapGroup("/demo").WithTags("Demo").AllowAnonymous();
        demo.MapGet("/services", (TimeProvider time) => TypedResults.Ok(ListServices(time.SwedishToday())));
        demo.MapGet("/machines", (TimeProvider time) => TypedResults.Ok(ListMachines(time.SwedishToday())));
        demo.MapGet("/machines/{machineId:int}/readings", Results<Ok<List<ReadingResponse>>, NotFound> (
            int machineId, TimeProvider time) =>
            CreateMachines(time.SwedishToday()).Find(machine => machine.Id == machineId) is DemoMachine found
                ? TypedResults.Ok(found.Readings.ConvertAll(ToResponse))
                : TypedResults.NotFound());
    }

    public static List<ServiceResponse> ListServices(DateOnly today) =>
        CreateMachines(today)
            .SelectMany(machine => machine.Plans, (machine, plan) => ServiceList.Forecast(
                machine.Id, machine.Name, plan.Id, plan.Name, plan.IntervalHours, plan.IntervalMonths,
                machine.Readings, [plan.LastDone], today))
            .MostUrgentFirst();

    /// <summary>The same machines to save in the database, for a visitor who tries the app as owner or driver.</summary>
    public static List<Machine> CopyMachines(string ownerId, string driverId, DateOnly today) =>
        CreateMachines(today).ConvertAll(demo =>
        {
            Machine machine = new()
            {
                OwnerId = ownerId,
                Name = demo.Name,
                Model = demo.Model,
                SerialNumber = demo.SerialNumber,
            };
            machine.Readings.AddRange(demo.Readings.Select(reading => new MachineReading
            {
                Date = reading.Date,
                Hours = reading.Hours,
                EnteredById = driverId,
            }));
            machine.Plans.AddRange(demo.Plans.Select(plan => new MachinePlan
            {
                Name = plan.Name,
                IntervalHours = plan.IntervalHours,
                IntervalMonths = plan.IntervalMonths,
                Done = { new PlanDone { Date = plan.LastDone.Date, Hours = plan.LastDone.Hours } },
            }));
            return machine;
        });

    private static List<MachineResponse> ListMachines(DateOnly today) =>
        CreateMachines(today).ConvertAll(machine => new MachineResponse(
            machine.Id, machine.Name, machine.Model, machine.SerialNumber, ToResponse(machine.Readings[0]), IsOwner: true));

    private static ReadingResponse ToResponse(Reading reading) => new(reading.Date, reading.Hours);

    // Counted back from today, so the demo shows one late service and some coming ones whatever day it is opened.
    // The latest reading comes first.
    private static List<DemoMachine> CreateMachines(DateOnly today)
    {
        Reading Read(int daysAgo, decimal hours) => new(today.AddDays(-daysAgo), hours);
        ServiceDone Done(int daysAgo, decimal hours) => new(today.AddDays(-daysAgo), hours);

        return
        [
            new(1, "Excavator", "22 tonnes, tracked", "DEMO-1",
                [Read(1, 1200), Read(29, 1060), Read(61, 900), Read(92, 745), Read(150, 455)],
                [
                    new(1, "Engine oil", 250, 12, Done(41, 1000)),
                    new(2, "Hydraulic filter", 1000, null, Done(140, 500)),
                ]),
            new(2, "Wheel loader", "15 tonnes", "DEMO-2",
                [Read(1, 3404), Read(29, 3292), Read(60, 3170), Read(90, 3050), Read(110, 2965)],
                [
                    new(3, "Fuel and air filters", 500, null, Done(102, 3000)),
                    new(4, "Transmission oil", 1000, 24, Done(102, 3000)),
                ]),
            new(3, "Dumper", "9 tonnes", "DEMO-3",
                [Read(1, 2210), Read(29, 2126), Read(62, 2030), Read(95, 1930), Read(390, 1060)],
                [
                    new(5, "Brake inspection", null, 12, new(today.AddMonths(-12).AddDays(-12), 1085)),
                    new(6, "Engine oil", 250, null, Done(38, 2100)),
                ]),
            // Hardly used, so the months run out before the hours.
            new(4, "Roller", "2.5 tonnes", "DEMO-4",
                [Read(1, 640), Read(29, 626), Read(200, 612), Read(320, 598)],
                [new(7, "Engine oil", 250, 12, new(today.AddMonths(-10), 600))]),
        ];
    }
}
