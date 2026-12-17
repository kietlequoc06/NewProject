namespace BookstorePOS.Domain.Contracts.Common;

public sealed record OperationResult(bool Succeeded, string? ErrorMessage = null)
{
    public static OperationResult Ok() => new(true, null);
    public static OperationResult Fail(string errorMessage) => new(false, errorMessage);
}

public sealed record OperationResult<T>(bool Succeeded, T? Data = default, string? ErrorMessage = null)
{
    public static OperationResult<T> Ok(T data) => new(true, data, null);
    public static OperationResult<T> Fail(string errorMessage) => new(false, default, errorMessage);
}
