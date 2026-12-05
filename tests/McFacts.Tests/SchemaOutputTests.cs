using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using McFacts.Cli;
using McFacts.Protocol.Queries;

namespace McFacts.Tests;

public class SchemaOutputTests
{
    private const string SchemaJson = """{"735-777":["container",[]]}""";

    [Fact]
    public void StdoutCarriesOnlyTheSchema()
    {
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        CliCommands.WriteSchema(Result(), stdout, stderr);

        var json = JsonNode.Parse(stdout.ToString());
        Assert.NotNull(json);
        Assert.Equal("735-777", json!.AsObject().Select(pair => pair.Key).Single());
        Assert.DoesNotContain("Id:", stdout.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void PreambleIsWrittenToDiagnostics()
    {
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        CliCommands.WriteSchema(Result(), stdout, stderr);

        var diagnostics = stderr.ToString();
        Assert.Contains("Id: play.toClient.teams", diagnostics, StringComparison.Ordinal);
        Assert.Contains("Name: Teams", diagnostics, StringComparison.Ordinal);
        Assert.Contains("ComplexityScore: 245", diagnostics, StringComparison.Ordinal);
        Assert.Contains("Tier: heavy", diagnostics, StringComparison.Ordinal);
    }

    private static SchemaResult Result() =>
        new("play.toClient.teams", "Teams", SchemaJson, 245, "heavy");
}
