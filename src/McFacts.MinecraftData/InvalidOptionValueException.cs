using System;

namespace MinecraftData;

public class InvalidOptionValueException : Exception
{
    public InvalidOptionValueException(string message)
        : base(message)
    {
    }
}
