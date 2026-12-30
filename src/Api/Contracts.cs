using System.ComponentModel.DataAnnotations;
using Hourmark.Domain;

namespace Hourmark.Api;

public sealed record RegisterRequest
{
    [Required, EmailAddress, MaxLength(256)]
    public required string Email { get; init; }

    [Required, MaxLength(128)]
    public required string Password { get; init; }
}

public sealed record LoginRequest
{
    [Required, MaxLength(256)]
    public required string Email { get; init; }

    [Required, MaxLength(128)]
    public required string Password { get; init; }
}

public enum TestRole
{
    Owner,
    Driver,
}

public sealed record StartTestRequest
{
    public required TestRole Role { get; init; }
}

public sealed record AccountResponse(bool IsTest);

public sealed record CreateMachineRequest
{
    [Required, MaxLength(100)]
    public required string Name { get; init; }

    [MaxLength(100)]
    public string? Model { get; init; }

    [MaxLength(100)]
    public string? SerialNumber { get; init; }
}

public sealed record MachineResponse(
    int Id, string Name, string? Model, string? SerialNumber, ReadingResponse? LatestReading, bool IsOwner);

public sealed record AddReadingRequest
{
    public required DateOnly Date { get; init; }

    [Range(0, 1_000_000)]
    public required decimal Hours { get; init; }
}

public sealed record ReadingResponse(DateOnly Date, decimal Hours);

public sealed record CreatePlanRequest
{
    [Required, MaxLength(100)]
    public required string Name { get; init; }

    [Range(1, 20_000)]
    public int? IntervalHours { get; init; }

    [Range(1, 120)]
    public int? IntervalMonths { get; init; }
}

public sealed record DriverResponse(string Id, string Email);

public sealed record InviteResponse(string Token);

public sealed record JoinRequest
{
    [Required, MaxLength(100)]
    public required string Token { get; init; }
}

public sealed record PlanResponse(int Id, string Name, int? IntervalHours, int? IntervalMonths);

public sealed record MarkAsDoneRequest
{
    public required DateOnly Date { get; init; }

    [Range(0, 1_000_000)]
    public required decimal Hours { get; init; }
}

public sealed record ServiceResponse(
    int MachineId,
    string MachineName,
    int PlanId,
    string PlanName,
    int? IntervalHours,
    int? IntervalMonths,
    ServiceDone? LastDone,
    ServiceForecast Forecast);
