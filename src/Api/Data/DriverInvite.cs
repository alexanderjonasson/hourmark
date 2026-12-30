namespace Hourmark.Api.Data;

/// <summary>A link that makes whoever opens it a driver, once. Only a hash is saved, so a leaked database gives no links.</summary>
public class DriverInvite
{
    public required byte[] TokenHash { get; set; }
    public required string OwnerId { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
