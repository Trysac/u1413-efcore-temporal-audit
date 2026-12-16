namespace Trysac.EfcoreTemporalAudit;

/// <summary>Marks an entity that is soft deleted: deleting sets the flag instead of removing the row.</summary>
public interface ISoftDeletable
{
    /// <summary>True once the entity has been deleted.</summary>
    bool IsDeleted { get; set; }

    /// <summary>UTC time of the delete, null while the entity is live.</summary>
    DateTime? DeletedAtUtc { get; set; }
}
