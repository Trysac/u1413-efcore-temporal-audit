using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Trysac.EfcoreTemporalAudit;

/// <summary>
/// Writes a history entry for every insert, update and delete saved through a context, and turns deletes of
/// <see cref="ISoftDeletable"/> entities into soft deletes. Inserts are recorded right after the save so that
/// store-generated keys are known.
/// </summary>
public sealed class AuditInterceptor : SaveChangesInterceptor
{
    private readonly Func<string?> _userProvider;
    private readonly TimeProvider _clock;
    private readonly ConditionalWeakTable<DbContext, List<PendingInsert>> _pending = new();

    /// <summary>Creates the interceptor.</summary>
    /// <param name="userProvider">Returns the current user; null or blank becomes "anonymous".</param>
    /// <param name="clock">Time source; defaults to the system clock.</param>
    /// <exception cref="ArgumentNullException"><paramref name="userProvider"/> is null.</exception>
    public AuditInterceptor(Func<string?> userProvider, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(userProvider);
        _userProvider = userProvider;
        _clock = clock ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        if (eventData.Context is not null)
        {
            Capture(eventData.Context);
        }
        return result;
    }

    /// <inheritdoc/>
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        if (eventData.Context is not null)
        {
            Capture(eventData.Context);
        }
        return ValueTask.FromResult(result);
    }

    /// <inheritdoc/>
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        if (eventData.Context is not null && Flush(eventData.Context))
        {
            eventData.Context.SaveChanges();
        }
        return result;
    }

    /// <inheritdoc/>
    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        if (eventData.Context is not null && Flush(eventData.Context))
        {
            await eventData.Context.SaveChangesAsync(cancellationToken);
        }
        return result;
    }

    /// <inheritdoc/>
    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        if (eventData.Context is not null)
        {
            _pending.Remove(eventData.Context);
        }
    }

    /// <inheritdoc/>
    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        SaveChangesFailed(eventData);
        return Task.CompletedTask;
    }

    private static bool IsTracked(EntityEntry entry)
    {
        return entry.Entity is not AuditEntry
            && (entry.State == EntityState.Added || entry.State == EntityState.Modified || entry.State == EntityState.Deleted);
    }

    private static Dictionary<string, PropertyChange> InsertChanges(EntityEntry entry)
    {
        var changes = new Dictionary<string, PropertyChange>(StringComparer.Ordinal);
        foreach (var property in entry.Properties)
        {
            changes[property.Metadata.Name] = new PropertyChange("null", AuditInternals.Json(property.CurrentValue, property.Metadata.ClrType));
        }
        return changes;
    }

    private static Dictionary<string, PropertyChange> DeleteChanges(EntityEntry entry)
    {
        var changes = new Dictionary<string, PropertyChange>(StringComparer.Ordinal);
        foreach (var property in entry.Properties)
        {
            changes[property.Metadata.Name] = new PropertyChange(AuditInternals.Json(property.CurrentValue, property.Metadata.ClrType), "null");
        }
        return changes;
    }

    private static Dictionary<string, PropertyChange> UpdateChanges(EntityEntry entry)
    {
        var changes = new Dictionary<string, PropertyChange>(StringComparer.Ordinal);
        foreach (var property in entry.Properties)
        {
            var type = property.Metadata.ClrType;
            var before = AuditInternals.Json(property.OriginalValue, type);
            var after = AuditInternals.Json(property.CurrentValue, type);
            if (!string.Equals(before, after, StringComparison.Ordinal))
            {
                changes[property.Metadata.Name] = new PropertyChange(before, after);
            }
        }
        return changes;
    }

    private static Dictionary<string, PropertyChange> DeleteOrSoftDelete(EntityEntry entry, DateTime now)
    {
        if (entry.Entity is not ISoftDeletable)
        {
            return DeleteChanges(entry);
        }
        entry.State = EntityState.Modified;
        entry.Property(nameof(ISoftDeletable.IsDeleted)).CurrentValue = true;
        entry.Property(nameof(ISoftDeletable.DeletedAtUtc)).CurrentValue = now;
        return UpdateChanges(entry);
    }

    private static AuditEntry Build(EntityEntry entry, AuditOperation operation, Dictionary<string, PropertyChange> changes, string user, DateTime now)
    {
        var key = entry.Metadata.FindPrimaryKey()
            ?? throw new AuditException("keyless_entity", "Entities without a primary key cannot be audited.");
        var keyText = string.Join('|', key.Properties.Select(p => AuditInternals.Key(entry.Property(p.Name).CurrentValue)));
        return new AuditEntry
        {
            EntityType = entry.Metadata.ClrType.FullName ?? entry.Metadata.ClrType.Name,
            EntityKey = keyText,
            Operation = operation,
            UserId = user,
            TimestampUtc = now,
            Changes = JsonSerializer.Serialize(changes),
        };
    }

    private string ResolveUser()
    {
        var user = _userProvider();
        if (string.IsNullOrWhiteSpace(user))
        {
            return "anonymous";
        }
        return user.Length > AuditLimits.MaxUserLength ? user[..AuditLimits.MaxUserLength] : user;
    }

    private void Capture(DbContext context)
    {
        _pending.Remove(context);
        context.ChangeTracker.DetectChanges();
        var now = _clock.GetUtcNow().UtcDateTime;
        var user = ResolveUser();
        var inserts = new List<PendingInsert>();
        var audits = new List<AuditEntry>();
        foreach (var entry in context.ChangeTracker.Entries().Where(IsTracked).ToList())
        {
            if (entry.State == EntityState.Added)
            {
                _ = InsertChanges(entry);
                inserts.Add(new PendingInsert(entry, user, now));
            }
            else if (entry.State == EntityState.Modified)
            {
                var changes = UpdateChanges(entry);
                if (changes.Count > 0)
                {
                    audits.Add(Build(entry, AuditOperation.Update, changes, user, now));
                }
            }
            else
            {
                audits.Add(Build(entry, AuditOperation.Delete, DeleteOrSoftDelete(entry, now), user, now));
            }
        }
        foreach (var audit in audits)
        {
            context.Add(audit);
        }
        if (inserts.Count > 0)
        {
            _pending.Add(context, inserts);
        }
    }

    private bool Flush(DbContext context)
    {
        if (!_pending.TryGetValue(context, out var inserts))
        {
            return false;
        }
        _pending.Remove(context);
        foreach (var insert in inserts)
        {
            context.Add(Build(insert.Entry, AuditOperation.Insert, InsertChanges(insert.Entry), insert.User, insert.Time));
        }
        return inserts.Count > 0;
    }

    private readonly record struct PendingInsert(EntityEntry Entry, string User, DateTime Time);
}
