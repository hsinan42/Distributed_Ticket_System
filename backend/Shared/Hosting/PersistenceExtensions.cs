using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Ticketing.Shared.Hosting;

public static class PersistenceExtensions
{
    /// <summary>
    /// Unique violations and concurrency conflicts are expected outcomes here (a lost seat race,
    /// a repeated Idempotency-Key). Whoever cannot handle a failure logs it, so EF Core does not
    /// need to report each one as an error first.
    /// </summary>
    public static DbContextOptionsBuilder QuietExpectedFailures(this DbContextOptionsBuilder options)
        => options.ConfigureWarnings(warnings => warnings.Log(
            (CoreEventId.SaveChangesFailed, LogLevel.Debug),
            (CoreEventId.OptimisticConcurrencyException, LogLevel.Debug),
            (RelationalEventId.CommandError, LogLevel.Debug)));
}
