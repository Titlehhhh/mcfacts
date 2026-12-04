using MinecraftData;

namespace ProtoCore;

/// <summary>
/// One or more <c>protocol.json</c> files could not be read or parsed. The loader reports every
/// failed file on stderr itself and then throws this exception to abort the load.
/// </summary>
public sealed class ProtocolLoadException : ProtocolDataException
{
    public ProtocolLoadException(string message, System.Exception innerException)
        : base(message, innerException)
    {
    }
}
