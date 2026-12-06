namespace CampusEvents.Core.Common;

public enum ErrorKind { None, Validation, NotFound, Forbidden }

public class ServiceResult
{
    public bool Succeeded => Kind == ErrorKind.None;
    public ErrorKind Kind { get; protected set; }
    public string? Error { get; protected set; }

    public static ServiceResult Ok() => new();
    public static ServiceResult Fail(string error) => new() { Kind = ErrorKind.Validation, Error = error };
    public static ServiceResult NotFound(string error = "Not found.") => new() { Kind = ErrorKind.NotFound, Error = error };
    public static ServiceResult Forbidden(string error = "You are not allowed to do this.") => new() { Kind = ErrorKind.Forbidden, Error = error };
}

public class ServiceResult<T> : ServiceResult
{
    public T? Value { get; private set; }
    public static ServiceResult<T> Ok(T value) => new() { Value = value };
    public new static ServiceResult<T> Fail(string error) => new() { Kind = ErrorKind.Validation, Error = error };
    public new static ServiceResult<T> NotFound(string error = "Not found.") => new() { Kind = ErrorKind.NotFound, Error = error };
    public new static ServiceResult<T> Forbidden(string error = "You are not allowed to do this.") => new() { Kind = ErrorKind.Forbidden, Error = error };
}

public record Actor(string UserId, bool IsAdmin);

public class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(Total / (double)PageSize);
}
