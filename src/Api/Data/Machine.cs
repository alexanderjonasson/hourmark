namespace Hourmark.Api.Data;

public class Machine
{
    public int Id { get; set; }
    public required string OwnerId { get; set; }
    public required string Name { get; set; }
    public string? Model { get; set; }
    public string? SerialNumber { get; set; }
    public List<MachineReading> Readings { get; } = [];
    public List<MachinePlan> Plans { get; } = [];
}
