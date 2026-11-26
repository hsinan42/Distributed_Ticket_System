using Microsoft.EntityFrameworkCore;
using PaymentService.Business.Abstractions;
using PaymentService.Domain.Entities;
using PaymentService.Infrastructure.Persistence;

namespace PaymentService.Infrastructure.Repositories;

public sealed class PaymentRepository(PaymentDbContext context) : IPaymentRepository
{
    public async Task<Payment?> LockByOrderAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        var payments = await context.Payments
            .FromSqlInterpolated($"""SELECT * FROM "Payments" WHERE "OrderId" = {orderId} FOR UPDATE""")
            .ToListAsync(cancellationToken);

        return payments.SingleOrDefault();
    }

    public void Add(Payment payment) => context.Payments.Add(payment);
}
