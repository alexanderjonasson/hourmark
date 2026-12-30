namespace Hourmark.Api.Data;

/// <summary>Someone who may see all machines of an owner and enter hours on them.</summary>
public class Driver
{
    public required string OwnerId { get; set; }
    public required string DriverId { get; set; }
}
