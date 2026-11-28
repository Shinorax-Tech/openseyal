using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Seyal.Data;

/// <summary>Model-scoped SQL queries over explicitly marked business history; organization filters remain active.</summary>
public static class EmployeeHistoryRegistry
{
    private static readonly ConditionalWeakTable<IModel, Registration[]> _models = new();

    public static void Initialize(AppDbContext db)
        => _ = Registrations(db);

    public static IReadOnlyList<Type> RegisteredTypes(AppDbContext db)
        => Array.AsReadOnly(Registrations(db).Select(r => r.EntityType).ToArray());

    public static Task<bool> HasRecordsBeforeAsync(AppDbContext db,
                                                   Guid employeeId,
                                                   DateOnly date,
                                                   CancellationToken ct = default)
        => HasRecordsAsync(db, employeeId, date, ct);

    public static Task<bool> HasRecordsAsync(AppDbContext db,
                                             Guid employeeId,
                                             CancellationToken ct = default)
        => HasRecordsAsync(db, employeeId, null, ct);

    private static async Task<bool> HasRecordsAsync(AppDbContext db,
                                                    Guid employeeId,
                                                    DateOnly? date,
                                                    CancellationToken ct)
    {
        foreach (var registration in Registrations(db))
        {
            if (await registration.Query(db, employeeId, date, ct))
                return true;
        }

        return false;
    }

    public static void ValidateModel(IReadOnlyModel model)
    {
        foreach (var entity in model.GetEntityTypes()
                                    .Where(e => typeof(IEmployeeDatedRecord).IsAssignableFrom(e.ClrType)))
        {
            var dates = entity.GetProperties().Where(p =>
                p.PropertyInfo?.GetCustomAttribute<EmployeeHistoryDateAttribute>() != null).ToArray();

            if (dates.Length != 1 || (dates[0].ClrType != typeof(DateOnly) && dates[0].ClrType != typeof(DateOnly?)))
            {
                throw new InvalidOperationException(
                    $"{entity.Name} must declare exactly one mapped employee history date.");
            }
        }
    }

    private static Registration[] Registrations(AppDbContext db)
        => _models.GetValue(
            db.Model,
            model => model.GetEntityTypes()
                          .Where(e => typeof(IEmployeeDatedRecord).IsAssignableFrom(e.ClrType))
                          .OrderBy(e => e.Name, StringComparer.Ordinal)
                          .Select(e =>
                          {
                              var dates = e.GetProperties().Where(p =>
                                  p.PropertyInfo?.GetCustomAttribute<EmployeeHistoryDateAttribute>() != null).ToArray();

                              if (dates.Length != 1 ||
                                  (dates[0].ClrType != typeof(DateOnly) && dates[0].ClrType != typeof(DateOnly?)))
                              {
                                  throw new InvalidOperationException(
                                      $"{e.Name} must declare exactly one mapped employee history date.");
                              }

                              var query = (HistoryQuery)typeof(EmployeeHistoryRegistry)
                                                        .GetMethod(
                                                            nameof(CreateQuery),
                                                            BindingFlags.NonPublic | BindingFlags.Static)!
                                                        .MakeGenericMethod(e.ClrType).Invoke(
                                                            null,
                                                            [dates[0].PropertyInfo!])!;

                              return new Registration(e.ClrType, query);
                          }).ToArray());

    private static HistoryQuery CreateQuery<T>(PropertyInfo dateProperty) where T : class, IEmployeeDatedRecord
    {
        var entity = Expression.Parameter(typeof(T), "record");
        var employee = Expression.Parameter(typeof(Guid), "employeeId");
        var date = Expression.Parameter(typeof(DateOnly?), "date");
        var value = Expression.Property(entity, dateProperty);
        Expression before = value.Type == typeof(DateOnly?)
                                ? Expression.AndAlso(
                                    Expression.Property(value, "HasValue"),
                                    Expression.LessThan(
                                        Expression.Property(value, "Value"),
                                        Expression.Property(date, "Value")))
                                : Expression.LessThan(value, Expression.Property(date, "Value"));
        var employeeProperty = Expression.Property(entity, nameof(IEmployeeDatedRecord.EmployeeId));
        var predicate = Expression.Lambda<Func<Guid, DateOnly?, Expression<Func<T, bool>>>>(
            Expression.Quote(
                Expression.Lambda<Func<T, bool>>(
                    Expression.AndAlso(
                        Expression.Equal(employeeProperty, employee),
                        Expression.OrElse(
                            Expression.Equal(date, Expression.Constant(null, typeof(DateOnly?))),
                            before)),
                    entity)),
            employee,
            date).Compile();

        return (db, id, boundary, ct) => db.Set<T>().IgnoreQueryFilters(["SoftDelete"])
                                           .AnyAsync(predicate(id, boundary), ct);
    }

    private delegate Task<bool> HistoryQuery(AppDbContext db, Guid employeeId, DateOnly? date, CancellationToken ct);

    private sealed record Registration(Type EntityType, HistoryQuery Query);
}