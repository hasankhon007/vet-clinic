namespace VetClinic.Application.Transactions;

/// <summary>Runs work that locks rows and then changes data. Implemented in Infrastructure.</summary>
public interface ITransactionRunner
{
    /// <summary>
    /// Runs the work in one database transaction. It is committed when the work ends and rolled back when the work
    /// throws. Rows locked by the work stay locked until then.
    /// </summary>
    Task RunAsync(Func<Task> work, CancellationToken cancellationToken);
}
