using Microsoft.EntityFrameworkCore;

namespace Ticketing.Shared.Messaging;

public static class InboxProcessor
{
    /// <summary>
    /// Runs <paramref name="handle"/> at most once per (message, consumer). The inbox row,
    /// the business changes and any new outbox rows commit or roll back together.
    /// </summary>
    /// <returns>False when the message had already been processed.</returns>
    public static async Task<bool> ProcessOnceAsync(
        DbContext context,
        Guid messageId,
        string consumer,
        Func<CancellationToken, Task> handle,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        // A concurrent delivery of the same message blocks here until the first one finishes.
        var inserted = await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "ProcessedMessages" ("MessageId", "Consumer", "ProcessedAt")
            VALUES ({messageId}, {consumer}, {DateTimeOffset.UtcNow})
            ON CONFLICT DO NOTHING
            """, cancellationToken);

        if (inserted == 0)
            return false;

        await handle(cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return true;
    }
}
