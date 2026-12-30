using Hourmark.Domain;

namespace Hourmark.Api;

/// <summary>What the start page and the demo have in common.</summary>
public static class ServiceList
{
    public static ServiceResponse Forecast(
        int machineId,
        string machineName,
        int planId,
        string planName,
        int? intervalHours,
        int? intervalMonths,
        IReadOnlyCollection<Reading> readings,
        IReadOnlyCollection<ServiceDone> done,
        DateOnly today) =>
        new(
            machineId,
            machineName,
            planId,
            planName,
            intervalHours,
            intervalMonths,
            done.MaxBy(service => (service.Date, service.Hours)),
            ServiceCalculator.Calculate(new ServicePlan(planName, intervalHours, intervalMonths), readings, done, today));

    public static List<ServiceResponse> MostUrgentFirst(this IEnumerable<ServiceResponse> services) =>
        services
            .OrderByDescending(service => service.Forecast.Status)
            .ThenBy(service => service.Forecast.DueDate)
            .ThenBy(service => service.MachineName)
            .ThenBy(service => service.PlanName)
            .ToList();
}
