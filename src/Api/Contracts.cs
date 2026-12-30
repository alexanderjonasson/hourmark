using System.ComponentModel.DataAnnotations;

namespace Hourmark.Api;

public sealed record CreateMachineRequest
{
    [Required, MaxLength(100)]
    public required string Name { get; init; }

    [MaxLength(100)]
    public string? Model { get; init; }

    [MaxLength(100)]
    public string? SerialNumber { get; init; }
}

public sealed record MachineResponse(int Id, string Name, string? Model, string? SerialNumber);

public sealed record AddReadingRequest
{
    public required DateOnly Date { get; init; }

    [Range(0, 1_000_000)]
    public required decimal Hours { get; init; }
}

public sealed record ReadingResponse(DateOnly Date, decimal Hours);
