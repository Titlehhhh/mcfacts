using Xunit;

namespace McFacts.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ProcessGlobalsCollection
{
    public const string Name = "ProcessGlobals";
}
