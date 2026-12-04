using System;
using System.Collections.Generic;
using System.IO;
using McFacts.Cli;
using MinecraftData;
using ProtoCore;

namespace McFacts.Tests;

/// <summary>
/// Every failure the command line can hit is mapped to one documented exit code, and the mapping
/// is by domain type: a BCL exception is a bug, never a data or request error.
/// </summary>
public class ExitCodeTests
{
    public static TheoryData<Exception, int> Cases => new()
    {
        { new ProtocolValidationException("problems"), 5 },
        { new ProtocolNotFoundException("missing"), 3 },
        { new ProtocolDataException("unreadable"), 4 },
        { new ProtocolLoadException("failed", new InvalidDataException("inner")), 4 },
        { new InvalidOptionValueException("bad value"), 2 },
        { new InvalidOperationException("invariant"), 1 },
        { new KeyNotFoundException("key"), 1 },
        { new ArgumentException("argument"), 1 },
        { new IOException("io"), 1 }
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void DomainExceptionsMapToTheirExitCode(Exception exception, int expected)
    {
        Assert.Equal(expected, CliApplication.ExitCodeFor(exception));
    }

    [Fact]
    public void ProtocolLoadExceptionIsADataErrorNotAnInternalInvariant()
    {
        var exception = new ProtocolLoadException("failed", new InvalidDataException("inner"));

        Assert.IsAssignableFrom<ProtocolDataException>(exception);
        Assert.False(exception is InvalidOperationException);
    }
}
