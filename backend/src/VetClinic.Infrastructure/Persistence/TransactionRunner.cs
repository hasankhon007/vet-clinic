using VetClinic.Application.Transactions;

namespace VetClinic.Infrastructure.Persistence;

internal sealed class TransactionRunner(AppDbContext dbContext) : ITransactionRunner
{
    public async Task RunAsync(Func<Task> work, CancellationToken cancellationToken)
    {
        // Disposing a transaction that was not committed rolls it back.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await work();
        await transaction.CommitAsync(cancellationToken);
    }
}
