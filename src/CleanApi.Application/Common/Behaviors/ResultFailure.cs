using System.Reflection;
using CleanApi.Domain.Common;

namespace CleanApi.Application.Common.Behaviors;

/// <summary>
/// Creates a failed <typeparamref name="TResponse"/> (<see cref="Result"/> or <see cref="Result{TValue}"/>) from an error,
/// so open generic behaviors can short-circuit the pipeline with a failure instead of throwing.
/// The factory is built once per response type.
/// </summary>
internal static class ResultFailure<TResponse>
{
    private static readonly Func<Error, TResponse> Factory = CreateFactory();

    public static TResponse From(Error error) => Factory(error);

    private static Func<Error, TResponse> CreateFactory()
    {
        var type = typeof(TResponse);

        if (type == typeof(Result))
        {
            return error => (TResponse)(object)Result.Failure(error);
        }

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Result<>))
        {
            return typeof(Result)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(m => m is { Name: nameof(Result.Failure), IsGenericMethodDefinition: true })
                .MakeGenericMethod(type.GetGenericArguments()[0])
                .CreateDelegate<Func<Error, TResponse>>();
        }

        return _ => throw new InvalidOperationException(
            $"Requests must return {nameof(Result)} or {nameof(Result)}<T>, but '{type}' is not a result type.");
    }
}
