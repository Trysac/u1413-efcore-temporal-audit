using System.Text.Json;

namespace Trysac.EfcoreTemporalAudit;

/// <summary>One history row: who changed which entity, when, and the changed values.</summary>
public sealed class AuditEntry
{
    /// <summary>Database identity of the row.</summary>
    public long Id { get; set; }

    /// <summary>Full CLR type name of the audited entity.</summary>
    public string EntityType { get; set; } = string.Empty;

    /// <summary>Primary key of the entity as invariant text (composite keys joined by a pipe).</summary>
    public string EntityKey { get; set; } = string.Empty;

    /// <summary>The operation.</summary>
    public AuditOperation Operation { get; set; }

    /// <summary>The user that made the change.</summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>UTC time of the change.</summary>
    public DateTime TimestampUtc { get; set; }

    /// <summary>JSON object mapping property name to old/new values.</summary>
    public string Changes { get; set; } = "{}";

    /// <summary>Parses <see cref="Changes"/>.</summary>
    /// <returns>Property name to change.</returns>
    /// <exception cref="AuditException">The stored JSON is corrupt (code corrupt_history).</exception>
    public IReadOnlyDictionary<string, PropertyChange> GetChanges()
    {
        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, PropertyChange>>(Changes);
            return parsed ?? new Dictionary<string, PropertyChange>();
        }
        catch (JsonException error)
        {
            throw new AuditException("corrupt_history", "The stored change set is not valid JSON.", error);
        }
    }
}
