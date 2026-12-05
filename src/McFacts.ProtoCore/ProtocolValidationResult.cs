namespace ProtoCore;

public sealed record ProtocolValidationResult(
    int ProtocolFileCount,
    IReadOnlyList<string> Problems);
