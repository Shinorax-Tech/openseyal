namespace Seyal.Features.Common;

internal static class ApiProblems
{
    public static Task WriteAsync(HttpContext context, int status, string message, string? propertyName = null)
        => context.Response.SendErrorsAsync(
            [new(propertyName ?? "Request", message)],
            status,
            cancellation: context.RequestAborted);
}