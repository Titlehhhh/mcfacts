namespace ProtoCore;

/// <summary>
/// One or more <c>protocol.json</c> files could not be read or parsed. The loader reports every
/// failed file on stderr itself and then throws this exception to abort the load.
/// </summary>
/// <remarks>
/// Derives from <see cref="InvalidOperationException"/> because that is the failure kind the CLI
/// maps to its load-error exit code (4); the command line therefore needs no special case here.
/// </remarks>
public sealed class ProtocolLoadException : InvalidOperationException
{
    public ProtocolLoadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
