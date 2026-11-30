namespace SpotPark.Application.Common;

public enum ServiceErrorType
{
    NotFound,
    Validation,
    Conflict,

    /// <summary>An external service (e.g. the payment gateway) failed.</summary>
    Unavailable
}

/// <summary>Outcome of a service operation that controllers map to HTTP status codes.</summary>
public class ServiceResult<T>
{
    public T? Value { get; private init; }
    public ServiceErrorType? ErrorType { get; private init; }
    public string? Error { get; private init; }
    public bool Success => ErrorType == null;

    public static ServiceResult<T> Ok(T value) => new() { Value = value };
    public static ServiceResult<T> NotFound(string error = "Not found") => new() { ErrorType = ServiceErrorType.NotFound, Error = error };
    public static ServiceResult<T> Invalid(string error) => new() { ErrorType = ServiceErrorType.Validation, Error = error };
    public static ServiceResult<T> Conflict(string error) => new() { ErrorType = ServiceErrorType.Conflict, Error = error };
    public static ServiceResult<T> Unavailable(string error) => new() { ErrorType = ServiceErrorType.Unavailable, Error = error };
}
