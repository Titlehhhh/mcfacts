using System.Text.Json;
using Protodef;
using Protodef.Enumerable;
using Protodef.Primitive;

namespace McFacts.Tests;

public class StrictReaderTests
{
    private static JsonException Fails(string typeJson, string? source = null)
    {
        var json = $"{{\"types\":{{\"T\":{typeJson}}}}}";
        return Assert.Throws<JsonException>(() => ProtodefProtocol.Deserialize(json, source));
    }

    [Fact]
    public void SwitchRequiresCompareTo()
    {
        var exception = Fails("""["switch", {"fields": {"1": "u8"}}]""");

        var message = exception.ToString();
        Assert.Contains("compareTo", message);
        Assert.Contains("switch", message);
    }

    [Fact]
    public void BitfieldNodeRequiresSize()
    {
        var exception = Fails("""["bitfield", [{"name": "x"}]]""");

        var message = exception.ToString();
        Assert.Contains("size", message);
        Assert.Contains("bitfield", message);
    }

    [Fact]
    public void BitfieldNodeRequiresName()
    {
        var exception = Fails("""["bitfield", [{"size": 1}]]""");

        var message = exception.ToString();
        Assert.Contains("name", message);
    }

    [Fact]
    public void RegistryEntryHolderRequiresBaseName()
    {
        var exception = Fails("""["registryEntryHolder", {"otherwise": {"name": "id", "type": "u8"}}]""");

        var message = exception.ToString();
        Assert.Contains("baseName", message);
        Assert.Contains("registryEntryHolder", message);
    }

    [Fact]
    public void BufferWithUnknownKeyIsRejected()
    {
        var exception = Fails("""["buffer", {"cntType": "u8"}]""");

        var message = exception.ToString();
        Assert.Contains("cntType", message);
        Assert.Contains("buffer", message);
    }

    [Fact]
    public void UnknownPayloadKeyIsRejected()
    {
        var exception = Fails("""["array", {"type": "u8", "bogus": 1}]""");

        var message = exception.ToString();
        Assert.Contains("bogus", message);
        Assert.Contains("array", message);
    }

    [Fact]
    public void BareConstructStringIsRejected()
    {
        var exception = Fails("\"container\"");

        var message = exception.ToString();
        Assert.Contains("container", message);
        Assert.Contains("requires a payload", message);
    }

    [Fact]
    public void ErrorMessageContainsJsonPath()
    {
        var exception = Fails(
            """["container",[{"name":"a","type":"u8"},{"name":"b","type":"u8"},{"name":"c","type":["switch",{"fields":{"1":"u8"}}]}]]""",
            "protocol.json");

        var message = exception.ToString();
        Assert.Contains("protocol.json", message);
        Assert.Contains("T.fields[2].type", message);
    }

    [Fact]
    public void MatchingWireIndexIsAccepted()
    {
        var container = Assert.IsType<ProtodefContainer>(TypeFactory.Parse(
            """["container",[{"wireIndex":0,"name":"a","type":"u8"},{"wireIndex":1,"name":"b","type":"u8"}]]"""));

        Assert.Equal(new int?[] { 0, 1 }, container.Fields.Select(field => field.WireIndex));
    }

    [Fact]
    public void MismatchedWireIndexIsRejected()
    {
        var exception = Fails("""["container",[{"wireIndex":5,"name":"a","type":"u8"}]]""");

        var message = exception.ToString();
        Assert.Contains("wireIndex", message);
        Assert.Contains("position 0", message);
    }

    [Fact]
    public void DuplicatePayloadKeyIsRejected()
    {
        var exception = Fails("""["array", {"type": "u8", "type": "u16"}]""");

        Assert.Contains("Duplicate key 'type'", exception.ToString());
    }

    [Fact]
    public void ExtraTypeArrayElementIsRejected()
    {
        var exception = Fails("""["container", [], "junk"]""");

        Assert.Contains("too many elements", exception.ToString());
    }

    [Fact]
    public void PstringWithNullCountTypeIsNotWritten()
    {
        var type = new ProtodefPrefixedString(new ProtodefVarInt()) { CountType = null! };

        Assert.Throws<JsonException>(() => type.ToJson());
    }

    [Fact]
    public void UnknownTypeMessagePointsAtTheNameTable()
    {
        var exception = Fails("""["mystery_construct", {}]""");

        Assert.Contains("ProtodefTypeNames", exception.ToString());
    }

    [Fact]
    public void NamespaceAndProtocolHaveKindNames()
    {
        Assert.Equal("namespace", ProtodefTypeAnalyzer.GetKindName(new ProtodefNamespace()));
        Assert.Equal(
            "protocol",
            ProtodefTypeAnalyzer.GetKindName(new ProtodefProtocol(
                new Dictionary<string, ProtodefType>(),
                new Dictionary<string, ProtodefNamespace>())));
    }
}
