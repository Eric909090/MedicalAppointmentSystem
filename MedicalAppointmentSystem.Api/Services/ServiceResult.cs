namespace MedicalAppointmentSystem.Api.Services;

public enum ResultStatus { Ok, NotFound, Conflict, Forbidden, Invalid }

public class ServiceResult
{
    public ResultStatus Status { get; init; }
    public string? Message { get; init; }
    public bool Succeeded => Status == ResultStatus.Ok;

    public static ServiceResult Ok() => new() { Status = ResultStatus.Ok };
    public static ServiceResult Fail(ResultStatus s, string message) => new() { Status = s, Message = message };
}

public class ServiceResult<T> : ServiceResult
{
    public T? Value { get; init; }

    public static ServiceResult<T> Ok(T value) => new() { Status = ResultStatus.Ok, Value = value };
    public new static ServiceResult<T> Fail(ResultStatus s, string message) => new() { Status = s, Message = message };
}
