using System;

namespace MinecraftData;

/// <summary>
/// The data checkout could not be used: it is missing, unreadable, not shaped like a
/// minecraft-data checkout, or a file in it could not be read or parsed.
/// </summary>
public class ProtocolDataException : Exception
{
    public ProtocolDataException(string message)
        : base(message)
    {
    }

    public ProtocolDataException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
