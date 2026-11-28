using System.Collections;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Seyal.Data;
using Seyal.Domain.Entities;

namespace Seyal.Features.Common;

/// <summary>
/// Isolates one item's entire mutation, including save preparation and relational side effects.
/// The caller owns the batch transaction and publishes events only after committing it.
/// </summary>
public sealed class BatchItemSavepoint : IAsyncDisposable
{
    private readonly TrackedEntity[] _baseline;
    private readonly AppDbContext _db;
    private readonly Dictionary<Guid, Guid?>? _designationParents;
    private readonly Dictionary<Guid, Guid?>? _employeeParents;
    private readonly int _index;
    private readonly string _name;
    private readonly BatchOperationResponse _response;
    private readonly IDbContextTransaction _transaction;
    private bool _saved;

    private BatchItemSavepoint(AppDbContext db, BatchOperationResponse response, int index)
    {
        _db = db;
        _response = response;
        _index = index;
        _transaction = db.Database.CurrentTransaction ??
                       throw new InvalidOperationException("A batch transaction is required.");
        _name = $"batch_item_{index}";
        db.ChangeTracker.DetectChanges();

        if (db.ChangeTracker.HasChanges())
            throw new InvalidOperationException("Begin the item savepoint before mutating tracked entities.");

        _baseline = db.ChangeTracker.Entries().Select(e => new TrackedEntity(e)).ToArray();
        _employeeParents = db.EmployeeHierarchy?.Parents.ToDictionary();
        _designationParents = db.DesignationHierarchy?.Parents.ToDictionary();
    }

    public async ValueTask DisposeAsync()
    {
        if (!_saved)
        {
            // Cleanup must also run when the request is cancelled or validation exits after a mutation.
            await _transaction.RollbackToSavepointAsync(_name, CancellationToken.None);
            _response.Successful.RemoveAll(s => s.Index == _index);
            RestoreTracker();
        }
        await _transaction.ReleaseSavepointAsync(_name, CancellationToken.None);
    }

    public static async Task<BatchItemSavepoint> BeginAsync(AppDbContext db,
                                                            BatchOperationResponse response,
                                                            int index,
                                                            CancellationToken ct)
    {
        var item = new BatchItemSavepoint(db, response, index);
        await item._transaction.CreateSavepointAsync(item._name, ct);

        return item;
    }

    public async Task<bool> SaveAsync(CancellationToken ct)
    {
        try
        {
            var changesAssignments = _db.ChangeTracker.Entries<EmployeeAssignment>()
                                        .Any(e => e.State is EntityState.Added or
                                                             EntityState.Modified or
                                                             EntityState.Deleted);
            await _db.SaveChangesAsync(ct);

            if (changesAssignments)
            {
                // Check the deferred exclusion while this item can still roll back independently.
                await _db.Database.ExecuteSqlRawAsync(
                    "SET CONSTRAINTS \"EX_EmployeeAssignments_ActiveDates\" IMMEDIATE; " +
                    "SET CONSTRAINTS \"EX_EmployeeAssignments_ActiveDates\" DEFERRED",
                    ct);
            }
            _saved = true;

            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            Fail(412, "IfMatch", "Precondition Failed: The entity has been modified by another user.");
        }
        catch (ApiException ex)
        {
            Fail(ex.StatusCode, ex.PropertyName ?? "Scope", ex.Message);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && IsItemError(pg))
        {
            FailDatabase((PostgresException)ex.InnerException!);
        }
        catch (PostgresException ex) when (IsItemError(ex))
        {
            FailDatabase(ex);
        }

        return false;
    }

    private static bool IsItemError(PostgresException ex)
        => ex.SqlState is PostgresErrorCodes.UniqueViolation or
                          PostgresErrorCodes.ForeignKeyViolation or
                          PostgresErrorCodes.CheckViolation or
                          PostgresErrorCodes.NotNullViolation or
                          PostgresErrorCodes.ExclusionViolation or
                          PostgresErrorCodes.StringDataRightTruncation;

    private void FailDatabase(PostgresException ex)
        => Fail(
            ex.SqlState is PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ExclusionViolation ? 409 : 400,
            "Database",
            "The item violates a database constraint.");

    private void Fail(int status, string field, string message)
    {
        _response.Successful.RemoveAll(s => s.Index == _index);
        _response.Failed.Add(new() { Index = _index, Status = status, Errors = new() { [field] = [message] } });
    }

    private void RestoreTracker()
    {
        var autoDetect = _db.ChangeTracker.AutoDetectChangesEnabled;
        _db.ChangeTracker.AutoDetectChangesEnabled = false;

        try
        {
            // Restore the same CLR objects: endpoints may hold preloaded lists of these entities.
            // Clear discards every newly tracked dependent/audit, including unidentified conflicts.
            _db.ChangeTracker.Clear();
            foreach (var entry in _baseline)
                entry.RestoreValues();
            foreach (var entry in _baseline)
                entry.RestoreNavigations();
            foreach (var entry in _baseline)
                entry.RestoreTracking();
            _db.EmployeeHierarchy = _employeeParents == null ? null : new(_employeeParents);
            _db.DesignationHierarchy = _designationParents == null ? null : new(_designationParents);
            _db.AuthorizationSnapshots.Clear();
        }
        finally { _db.ChangeTracker.AutoDetectChangesEnabled = autoDetect; }
    }

    private sealed class TrackedEntity
    {
        private readonly PropertyValues _current;
        private readonly (INavigationBase Metadata, object? Value, bool Loaded)[] _navigations;
        private readonly PropertyValues _original;
        private EntityEntry _entry;

        public TrackedEntity(EntityEntry entry)
        {
            _entry = entry;
            _current = Snapshot(entry.CurrentValues);
            _original = Snapshot(entry.OriginalValues);
            _navigations =
            [
                .. entry.Navigations.Select(n =>
                    (n.Metadata,
                     n.Metadata.IsCollection
                         ? ((IEnumerable?)n.CurrentValue)?.Cast<object>().ToArray()
                         : n.CurrentValue,
                     n.IsLoaded))
            ];
        }

        private static PropertyValues Snapshot(PropertyValues values)
        {
            var snapshot = values.Clone();
            foreach (var property in values.Properties)
                snapshot[property] = property.GetValueComparer().Snapshot(values[property]) ?? values[property];

            return snapshot;
        }

        public void RestoreValues()
        {
            // Clear removes EF's internal identity map entries. Resolve a fresh handle for this CLR object.
            _entry = _entry.Context.Entry(_entry.Entity);
            _entry.CurrentValues.SetValues(_current);
        }

        public void RestoreNavigations()
        {
            foreach (var (metadata, value, _) in _navigations)
            {
                if (metadata.IsCollection)
                {
                    var accessor = metadata.GetCollectionAccessor()!;
                    var collection = (IEnumerable?)_entry.Navigation(metadata.Name).CurrentValue;
                    foreach (var entity in collection?.Cast<object>().ToArray() ?? [])
                        accessor.Remove(_entry.Entity, entity);
                    foreach (var entity in (object[]?)value ?? [])
                        accessor.Add(_entry.Entity, entity, false);
                }
                else
                    _entry.Navigation(metadata.Name).CurrentValue = value;
            }
        }

        public void RestoreTracking()
        {
            _entry.State = EntityState.Unchanged;
            _entry.OriginalValues.SetValues(_original);
            foreach (var (metadata, _, loaded) in _navigations)
                _entry.Navigation(metadata.Name).IsLoaded = loaded;
        }
    }
}