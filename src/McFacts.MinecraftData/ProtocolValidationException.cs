using System;

namespace MinecraftData;

/// <summary>
/// The data loaded, but failed its integrity check. The problems themselves are reported on
/// stderr; this exception carries the summary and tells the command line which exit code to use.
/// </summary>
public class ProtocolValidationException : Exception
{
    public ProtocolValidationException(string message)
        : base(message)
    {
    }
}
