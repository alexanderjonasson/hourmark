namespace Hourmark.Api.Data;

/// <summary>Marks an account that a visitor got from a test button. It is deleted with everything in it.</summary>
public class TestAccount
{
    public required string UserId { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
