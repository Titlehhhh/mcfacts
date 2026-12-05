using System;

namespace MinecraftData;

public class ProtocolValidationException : Exception
{
    public ProtocolValidationException(string message)
        : base(message)
    {
    }
}
