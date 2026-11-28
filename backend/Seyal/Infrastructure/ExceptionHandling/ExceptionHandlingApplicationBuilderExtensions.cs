using Npgsql;
using Seyal.Features.Common;

namespace Seyal.Infrastructure.ExceptionHandling;

public static class ExceptionHandlingApplicationBuilderExtensions
{
    public static IApplicationBuilder UseSeyalExceptionHandling(this IApplicationBuilder app)
    {
        return app.Use(async (context, next) =>
        {
            try { await next(context); }
            catch (DbUpdateConcurrencyException) when (!context.Response.HasStarted)
            {
                await ApiProblems.WriteAsync(context, 412, "The resource or a dependency changed concurrently.");
            }
            catch (DbUpdateException ex) when (!context.Response.HasStarted &&
                                               ex.InnerException is PostgresException
                                               {
                                                   SqlState: PostgresErrorCodes.UniqueViolation
                                               })
            {
                await ApiProblems.WriteAsync(context, 409, "An active resource already exists for this scope.");
            }
            catch (ApiException ex) when (!context.Response.HasStarted)
            {
                await ApiProblems.WriteAsync(context, ex.StatusCode, ex.Message, ex.PropertyName);
            }
        });
    }
}