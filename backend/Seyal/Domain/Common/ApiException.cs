namespace Seyal.Domain.Common;

/// <summary>
/// An expected application failure, shared by services, persistence guards and endpoints.
/// The HTTP boundary renders it as problem details; batch handlers retain it as an item failure.
/// </summary>
public sealed class ApiException(int statusCode, string message, string? propertyName = null) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string? PropertyName { get; } = propertyName;
}