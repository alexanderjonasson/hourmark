namespace Hourmark.Api.Data;

public class MachinePlan
{
    public int Id { get; set; }
    public int MachineId { get; set; }
    public required string Name { get; set; }
    public int? IntervalHours { get; set; }
    public int? IntervalMonths { get; set; }
    public List<PlanDone> Done { get; } = [];
}
