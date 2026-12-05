namespace Shuttle.Middleware;

/// <summary>
///     Invokes the remainder of the chain.  The token passed is the one that the downstream middleware receive, which
///     allows a middleware to substitute a linked token.
/// </summary>
public delegate Task MiddlewareDelegate(CancellationToken cancellationToken);
