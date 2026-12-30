namespace Hourmark.Domain;

public enum ServiceStatus { Unknown, Later, DueSoon, Overdue }

public enum DueReason { Hours, Months }

public record ServiceForecast(
    ServiceStatus Status,
    DateOnly? DueDate,
    DueReason? Reason,
    decimal? HoursLeft,
    decimal? UsePerDay);
