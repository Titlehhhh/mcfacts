using System;

namespace MinecraftData;

/// <summary>
/// The value supplied for an option or argument does not name a valid choice.
/// </summary>
public class InvalidOptionValueException : Exception
{
    public InvalidOptionValueException(string message)
        : base(message)
    {
    }
}
