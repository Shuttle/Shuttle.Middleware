using System.Transactions;

namespace Shuttle.Middleware.Tests;

/// <summary>
///     Written against `object`, so (through contravariance) it may be used in any composite middleware.
/// </summary>
public interface ITransactionScopeMiddleware : IMiddleware<object>;

public class TransactionScopeMiddleware(ITrace trace) : ITransactionScopeMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<object> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        using var scope = new TransactionScope(TransactionScopeOption.RequiresNew, TransactionScopeAsyncFlowOption.Enabled);

        trace.Entries.Add("transaction-begin");

        await next(cancellationToken);

        scope.Complete();

        trace.Entries.Add("transaction-complete");
    }
}
