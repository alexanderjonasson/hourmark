namespace Hourmark.Api.Data;

public class PlanDone
{
    public int PlanId { get; set; }
    public DateOnly Date { get; set; }
    public decimal Hours { get; set; }
}
