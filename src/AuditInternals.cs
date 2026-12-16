using System.Globalization;
using System.Text.Json;

namespace Trysac.EfcoreTemporalAudit;

internal static class AuditInternals
{
    internal static string Key(object? value)
    {
        return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
    }

    internal static string Json(object? value, Type type)
    {
        var text = JsonSerializer.Serialize(value, type);
        if (text.Length > AuditLimits.MaxValueJsonLength)
        {
            throw new AuditException("value_too_large", "A property value is too large to be recorded in the history.");
        }
        return text;
    }

    internal static DateTime AsUtc(DateTime value)
    {
        return value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
    }
}
