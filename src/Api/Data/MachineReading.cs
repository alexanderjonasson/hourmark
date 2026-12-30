namespace Hourmark.Api.Data;

public class MachineReading
{
    public int MachineId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Hours { get; set; }

    /// <summary>Null for readings from before there were drivers.</summary>
    public string? EnteredById { get; set; }
}
