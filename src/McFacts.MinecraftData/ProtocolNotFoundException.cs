using System;

namespace MinecraftData;

/// <summary>
/// The requested thing — a packet, a type, a protocol version — is not in the data.
/// </summary>
public class ProtocolNotFoundException : Exception
{
    public ProtocolNotFoundException(string message)
        : base(message)
    {
    }
}
