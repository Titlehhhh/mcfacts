using System;
using System.Collections.Generic;
using MinecraftData;

namespace ProtoCore;

public sealed class ProtocolLoadException : ProtocolDataException
{
    public ProtocolLoadException(
        string message,
        IReadOnlyList<string> details,
        Exception innerException)
        : base(message, innerException)
    {
        Details = details;
    }

    public ProtocolLoadException(string message, Exception innerException)
        : this(message, [innerException.Message], innerException)
    {
    }

    public IReadOnlyList<string> Details { get; }
}
