namespace Trysac.EfcoreTemporalAudit;

/// <summary>Base error of this library; <see cref="Code"/> is a stable machine-readable identifier.</summary>
public class AuditException : Exception
{
    /// <summary>Code used when none is given.</summary>
    public const string DefaultCode = "audit_error";

    /// <summary>Creates an error with the default code.</summary>
    public AuditException()
        : this(DefaultCode, "audit error")
    {
    }

    /// <summary>Creates an error with a message and the default code.</summary>
    /// <param name="message">The message.</param>
    public AuditException(string message)
        : this(DefaultCode, message)
    {
    }

    /// <summary>Creates an error with a message, a cause and the default code.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public AuditException(string message, Exception innerException)
        : base(message, innerException)
    {
        Code = DefaultCode;
    }

    /// <summary>Creates an error with a code and a message.</summary>
    /// <param name="code">Stable machine-readable code.</param>
    /// <param name="message">The message (never contains input data).</param>
    public AuditException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    /// <summary>Creates an error with a code, a message and a cause.</summary>
    /// <param name="code">Stable machine-readable code.</param>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public AuditException(string code, string message, Exception innerException)
        : base(message, innerException)
    {
        Code = code;
    }

    /// <summary>Stable machine-readable code of the error.</summary>
    public string Code { get; }
}
