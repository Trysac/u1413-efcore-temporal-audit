namespace Trysac.EfcoreTemporalAudit;

/// <summary>Kind of change recorded in a history entry.</summary>
public enum AuditOperation
{
    /// <summary>The entity was inserted.</summary>
    Insert = 0,

    /// <summary>The entity was updated.</summary>
    Update = 1,

    /// <summary>The entity was deleted (soft or hard).</summary>
    Delete = 2,
}
