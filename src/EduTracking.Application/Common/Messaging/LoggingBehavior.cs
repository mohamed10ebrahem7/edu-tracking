using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;

namespace EduTracking.Application.Common.Messaging;

/// <summary>
/// Wraps every command and query: logs how long it took at debug level, a warning when it is
/// slow, and the request name when it throws. Request contents are not logged, since forms
/// carry passwords and personal details.
/// </summary>
public sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    /// <summary>Requests slower than this are logged as warnings.</summary>
    public static readonly TimeSpan SlowThreshold = TimeSpan.FromMilliseconds(500);

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var name = typeof(TRequest).Name;
        var timer = Stopwatch.StartNew();
        try
        {
            var response = await next();
            timer.Stop();

            if (timer.Elapsed > SlowThreshold)
            {
                logger.LogWarning("{Request} took {Elapsed} ms", name, timer.ElapsedMilliseconds);
            }
            else
            {
                logger.LogDebug("{Request} took {Elapsed} ms", name, timer.ElapsedMilliseconds);
            }

            return response;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "{Request} failed after {Elapsed} ms", name, timer.ElapsedMilliseconds);
            throw;
        }
    }
}
