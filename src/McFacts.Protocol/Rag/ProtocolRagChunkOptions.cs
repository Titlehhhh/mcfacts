using System;

namespace McFacts.Protocol.Rag;

public sealed record ProtocolRagChunkOptions
{
    public ProtocolRagChunkOptions(
        int MaxTextChars = 900,
        int MaxBodyChars = 360,
        int MaxListItems = 16,
        int FieldBatchSize = 6,
        int CaseBatchSize = 16)
    {
        RequirePositive(MaxTextChars, nameof(MaxTextChars));
        RequirePositive(MaxBodyChars, nameof(MaxBodyChars));
        RequirePositive(MaxListItems, nameof(MaxListItems));
        RequirePositive(FieldBatchSize, nameof(FieldBatchSize));
        RequirePositive(CaseBatchSize, nameof(CaseBatchSize));

        this.MaxTextChars = MaxTextChars;
        this.MaxBodyChars = MaxBodyChars;
        this.MaxListItems = MaxListItems;
        this.FieldBatchSize = FieldBatchSize;
        this.CaseBatchSize = CaseBatchSize;
    }

    public int MaxTextChars { get; }
    public int MaxBodyChars { get; }
    public int MaxListItems { get; }
    public int FieldBatchSize { get; }
    public int CaseBatchSize { get; }

    private static void RequirePositive(int value, string name)
    {
        if (value <= 0)
            throw new ArgumentOutOfRangeException(name, value, $"{name} must be positive.");
    }
}
