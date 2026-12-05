using System;

namespace MinecraftData;

public class ProtocolNotFoundException : Exception
{
    public ProtocolNotFoundException(string message)
        : base(message)
    {
    }
}
