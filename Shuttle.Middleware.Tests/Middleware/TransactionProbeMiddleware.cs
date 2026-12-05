using System.Transactions;

namespace Shuttle.Middleware.Tests;

public interface ITransactionProbeMiddleware : IMiddleware<object>;

public class TransactionProbeMiddleware(ITrace trace) : ITransactionProbeMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<object> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        await Task.Yield();

        trace.HadTransaction = Transaction.Current != null;

        await next(cancellationToken);
    }
}
