namespace McFacts.Protocol.Graph;

internal static class ProtocolNodeLabels
{
    public static string ForId(string id)
    {
        var prefix = id.IndexOf(':');
        var name = prefix >= 0 ? id[(prefix + 1)..] : id;
        var dot = name.LastIndexOf('.');
        return dot >= 0 ? name[(dot + 1)..] : name;
    }
}
