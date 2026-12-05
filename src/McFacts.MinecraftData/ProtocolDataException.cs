using System;

namespace MinecraftData;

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
