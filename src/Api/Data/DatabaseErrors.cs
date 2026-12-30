using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Hourmark.Api.Data;

public static class DatabaseErrors
{
    private const int DuplicateKey = 2627;
    private const int DuplicateIndexValue = 2601;

    /// <summary>True when another request saved the same thing first, for example after a double click.</summary>
    public static bool IsDuplicateKey(this DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: DuplicateKey or DuplicateIndexValue };
}
