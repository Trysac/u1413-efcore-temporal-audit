using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Trysac.EfcoreTemporalAudit;

/// <summary>Reads history and restores entities to a past state.</summary>
public static class AuditReader
{
    /// <summary>Loads the history of one entity, oldest first.</summary>
    /// <typeparam name="T">Entity type.</typeparam>
    /// <param name="context">The context.</param>
    /// <param name="key">Primary key of the entity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The entries ordered by time then id.</returns>
    /// <exception cref="AuditException">The history exceeds <see cref="AuditLimits.MaxHistoryEntries"/> (history_too_large).</exception>
    public static async Task<IReadOnlyList<AuditEntry>> GetHistoryAsync<T>(this DbContext context, object key, CancellationToken cancellationToken = default)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(key);
        var type = typeof(T).FullName ?? typeof(T).Name;
        var keyText = AuditInternals.Key(key);
        var rows = await context.Set<AuditEntry>().AsNoTracking()
            .Where(a => a.EntityType == type && a.EntityKey == keyText)
            .Take(AuditLimits.MaxHistoryEntries + 1)
            .ToListAsync(cancellationToken);
        if (rows.Count > AuditLimits.MaxHistoryEntries)
        {
            throw new AuditException("history_too_large", "The history of the entity is too large to load.");
        }
        foreach (var row in rows)
        {
            row.TimestampUtc = AuditInternals.AsUtc(row.TimestampUtc);
        }
        return rows.OrderBy(a => a.TimestampUtc).ThenBy(a => a.Id).ToList();
    }

    /// <summary>Rebuilds the property values an entity had at a date by replaying its history.</summary>
    /// <typeparam name="T">Entity type.</typeparam>
    /// <param name="context">The context.</param>
    /// <param name="key">Primary key of the entity.</param>
    /// <param name="atUtc">The date (inclusive, UTC).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Property name to value, or null when the entity did not exist (or was hard deleted) then.</returns>
    /// <exception cref="AuditException">Unknown entity type or corrupt history.</exception>
    public static async Task<IReadOnlyDictionary<string, object?>?> GetStateAtAsync<T>(this DbContext context, object key, DateTime atUtc, CancellationToken cancellationToken = default)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(context);
        var entityType = context.Model.FindEntityType(typeof(T))
            ?? throw new AuditException("unknown_entity_type", "The type is not part of the model.");
        var history = await context.GetHistoryAsync<T>(key, cancellationToken);
        var at = AuditInternals.AsUtc(atUtc);
        var soft = typeof(ISoftDeletable).IsAssignableFrom(typeof(T));
        Dictionary<string, string>? state = null;
        foreach (var entry in history)
        {
            if (entry.TimestampUtc > at)
            {
                break;
            }
            if (entry.Operation == AuditOperation.Delete && !soft)
            {
                state = null;
                continue;
            }
            if (entry.Operation == AuditOperation.Insert)
            {
                state = new Dictionary<string, string>(StringComparer.Ordinal);
            }
            state ??= new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (name, change) in entry.GetChanges())
            {
                state[name] = change.New;
            }
        }
        if (state is null)
        {
            return null;
        }
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (name, json) in state)
        {
            var property = entityType.FindProperty(name);
            if (property is null)
            {
                continue;
            }
            try
            {
                result[name] = JsonSerializer.Deserialize(json, property.ClrType);
            }
            catch (JsonException error)
            {
                throw new AuditException("corrupt_history", "A stored value cannot be read back.", error);
            }
        }
        return result;
    }

    /// <summary>
    /// Sets an entity back to the state it had at a date (re-adding it when it no longer exists). The caller
    /// saves the context, which records the restore as a normal change.
    /// </summary>
    /// <typeparam name="T">Entity type with a single-column key and a parameterless constructor.</typeparam>
    /// <param name="context">The context.</param>
    /// <param name="key">Primary key of the entity.</param>
    /// <param name="atUtc">The date (inclusive, UTC).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The tracked entity.</returns>
    /// <exception cref="AuditException">Codes: unknown_entity_type, composite_key_unsupported, invalid_key, not_existing_at_date.</exception>
    public static async Task<T> RestoreAsync<T>(this DbContext context, object key, DateTime atUtc, CancellationToken cancellationToken = default)
        where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(key);
        var entityType = context.Model.FindEntityType(typeof(T))
            ?? throw new AuditException("unknown_entity_type", "The type is not part of the model.");
        var primaryKey = entityType.FindPrimaryKey();
        if (primaryKey is null || primaryKey.Properties.Count != 1)
        {
            throw new AuditException("composite_key_unsupported", "Restore supports entities with a single-column key only.");
        }
        var keyProperty = primaryKey.Properties[0];
        if (!keyProperty.ClrType.IsInstanceOfType(key))
        {
            throw new AuditException("invalid_key", "The key does not match the type of the primary key.");
        }
        var state = await context.GetStateAtAsync<T>(key, atUtc, cancellationToken)
            ?? throw new AuditException("not_existing_at_date", "The entity did not exist at the requested date.");

        var parameter = Expression.Parameter(typeof(T), "e");
        var keyAccess = Expression.Call(typeof(EF), nameof(EF.Property), new[] { keyProperty.ClrType }, parameter, Expression.Constant(keyProperty.Name));
        var predicate = Expression.Lambda<Func<T, bool>>(Expression.Equal(keyAccess, Expression.Constant(key, keyProperty.ClrType)), parameter);
        var existing = await context.Set<T>().IgnoreQueryFilters().FirstOrDefaultAsync(predicate, cancellationToken);

        var entity = existing ?? new T();
        var entry = context.Entry(entity);
        foreach (var (name, value) in state)
        {
            var property = entityType.FindProperty(name);
            if (property is null || property.IsShadowProperty() || (existing is not null && name == keyProperty.Name))
            {
                continue;
            }
            if (value is null && !property.IsNullable)
            {
                continue;
            }
            entry.Property(name).CurrentValue = value;
        }
        if (existing is null)
        {
            context.Add(entity);
        }
        return entity;
    }
}
