namespace Hourmark.Api.Data;

public class MachineReading
{
    public int MachineId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Hours { get; set; }
}
