namespace Trysac.EfcoreTemporalAudit;

/// <summary>Size limits enforced by the library.</summary>
public static class AuditLimits
{
    /// <summary>Maximum length of the JSON text of one property value.</summary>
    public const int MaxValueJsonLength = 1_048_576;

    /// <summary>Maximum number of history entries loaded for one entity.</summary>
    public const int MaxHistoryEntries = 10_000;

    /// <summary>Maximum length of a stored user identifier; longer values are truncated.</summary>
    public const int MaxUserLength = 256;
}
