namespace Trysac.EfcoreTemporalAudit;

/// <summary>Old and new value of one property, each as JSON text ("null" when absent).</summary>
/// <param name="Old">JSON of the value before the change.</param>
/// <param name="New">JSON of the value after the change.</param>
public sealed record PropertyChange(string Old, string New);
