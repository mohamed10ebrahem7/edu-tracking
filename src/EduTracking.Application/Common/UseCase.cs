using EduTracking.Domain.Common;

namespace EduTracking.Application.Common;

internal static class UseCase
{
    /// <summary>Runs a command, translating broken domain rules into a validation error.</summary>
    public static async Task<Result<T>> RunAsync<T>(Func<Task<Result<T>>> action)
    {
        try
        {
            return await action();
        }
        catch (DomainException ex)
        {
            return Error.Validation(ex.Message);
        }
    }

    public static async Task<Result> RunAsync(Func<Task<Result>> action)
    {
        try
        {
            return await action();
        }
        catch (DomainException ex)
        {
            return Error.Validation(ex.Message);
        }
    }
}
