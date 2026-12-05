using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using McFacts.Protocol.Rag;
using McFacts.Protocol.Repository;
using Protodef;
using Protodef.Enumerable;
using Protodef.Primitive;

namespace McFacts.Tests;

public class RagChunkerTests
{
    private const string TypeId = "play.toClient.sample_type";
    private static readonly ProtocolRange Range = new(735, 777);

    [Fact]
    public void TinyCharacterBudgetIsNeverExceeded()
    {
        var chunker = new ProtocolRagChunker(
            new StubRepository(SampleType()),
            options: new ProtocolRagChunkOptions(MaxTextChars: 1));

        var chunks = chunker.BuildTypeChunks(TypeId);

        Assert.NotEmpty(chunks);
        Assert.All(chunks, chunk => Assert.True(
            chunk.Text.Length <= 1,
            $"chunk '{chunk.Id}' is {chunk.Text.Length} characters long"));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(16)]
    [InlineData(40)]
    public void CharacterBudgetIsNeverExceeded(int maxChars)
    {
        var chunker = new ProtocolRagChunker(
            new StubRepository(SampleType()),
            options: new ProtocolRagChunkOptions(MaxTextChars: maxChars));

        var chunks = chunker.BuildTypeChunks(TypeId);

        Assert.All(chunks, chunk => Assert.True(
            chunk.Text.Length <= maxChars,
            $"chunk '{chunk.Id}' is {chunk.Text.Length} characters long"));
    }

    [Fact]
    public void NonPositiveOptionIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProtocolRagChunkOptions(MaxTextChars: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProtocolRagChunkOptions(MaxBodyChars: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProtocolRagChunkOptions(MaxListItems: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProtocolRagChunkOptions(FieldBatchSize: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProtocolRagChunkOptions(CaseBatchSize: -5));
    }

    [Fact]
    public void UnknownKindIsRejected()
    {
        var chunker = new ProtocolRagChunker(new StubRepository(SampleType()));

        Assert.Throws<ArgumentException>(() => chunker.BuildChunks("bogus"));
        Assert.Throws<ArgumentException>(() => chunker.BuildChunks(""));
    }

    [Fact]
    public void RepeatedRunsProduceIdenticalChunks()
    {
        var chunker = new ProtocolRagChunker(new StubRepository(SampleType()));

        var first = chunker.BuildTypeChunks(TypeId);
        var second = chunker.BuildTypeChunks(TypeId);

        AssertSameChunks(first, second);
    }

    [Fact]
    public void ChildOrderDoesNotChangeChunks()
    {
        var forward = new ProtocolRagChunker(new StubRepository(SampleType(reverse: false)));
        var reverse = new ProtocolRagChunker(new StubRepository(SampleType(reverse: true)));

        AssertSameChunks(forward.BuildTypeChunks(TypeId), reverse.BuildTypeChunks(TypeId));
    }

    [Fact]
    public void ContentHashCoversTruncatedBodyTail()
    {
        var first = BuildRangeChunks(count: 1);
        var second = BuildRangeChunks(count: 2);

        var firstChunk = first.Single(chunk => chunk.ChunkKind == "array");
        var secondChunk = second.Single(chunk => chunk.ChunkKind == "array");

        Assert.Equal(firstChunk.Text, secondChunk.Text);
        Assert.NotEqual(firstChunk.ContentHash, secondChunk.ContentHash);
    }

    [Fact]
    public void DeepTreeDoesNotScaleQuadratically()
    {
        var shallow = MeasureDepth(20);
        var deep = MeasureDepth(40);

        Assert.True(
            deep < shallow * 3.0,
            $"depth 20 took {shallow:F1} ms, depth 40 took {deep:F1} ms (ratio {deep / shallow:F2})");
    }

    private static IReadOnlyList<ProtocolRagChunk> BuildRangeChunks(int count)
    {
        var chunker = new ProtocolRagChunker(
            new StubRepository(TypeFactory.Container(
                ("payload", new ProtodefArray { Type = new ProtodefString(), Count = count }))),
            options: new ProtocolRagChunkOptions(MaxBodyChars: 25, MaxTextChars: 2000));

        return chunker.BuildTypeChunks(TypeId);
    }

    private static double MeasureDepth(int depth)
    {
        var chunker = new ProtocolRagChunker(
            new StubRepository(BuildChain(depth)),
            options: new ProtocolRagChunkOptions(MaxTextChars: 200));

        for (var warmup = 0; warmup < 25; warmup++)
            chunker.BuildTypeChunks(TypeId);

        const int iterations = 150;
        var stopwatch = Stopwatch.StartNew();
        for (var iteration = 0; iteration < iterations; iteration++)
            chunker.BuildTypeChunks(TypeId);
        stopwatch.Stop();

        return stopwatch.Elapsed.TotalMilliseconds;
    }

    private static ProtodefType BuildChain(int depth)
    {
        ProtodefType current = new ProtodefString();
        for (var level = 0; level < depth; level++)
            current = new ProtodefArray { Type = current, Count = 1 };

        return current;
    }

    private static ProtodefType SampleType(bool reverse = false)
    {
        var fields = new List<(string? Name, ProtodefType Type)>
        {
            ("team_name", new ProtodefString()),
            ("mode", new ProtodefVarInt()),
            ("payload", TypeFactory.Container(
                ("label", new ProtodefString()),
                ("values", new ProtodefArray { Type = new ProtodefVarInt(), Count = 3 })))
        };
        if (reverse) fields.Reverse();

        return TypeFactory.Container([.. fields]);
    }

    private static void AssertSameChunks(
        IReadOnlyList<ProtocolRagChunk> expected,
        IReadOnlyList<ProtocolRagChunk> actual)
    {
        Assert.Equal(expected.Count, actual.Count);

        for (var index = 0; index < expected.Count; index++)
        {
            Assert.Equal(expected[index].Id, actual[index].Id);
            Assert.Equal(expected[index].Text, actual[index].Text);
            Assert.Equal(expected[index].ContentHash, actual[index].ContentHash);
            Assert.Equal(expected[index].Fields, actual[index].Fields);
            Assert.Equal(expected[index].Kinds, actual[index].Kinds);
            Assert.Equal(expected[index].Categories, actual[index].Categories);
        }
    }

    private sealed class StubRepository : IProtocolRepository
    {
        private readonly TypeHistory _type;

        public StubRepository(ProtodefType root)
        {
            _type = new TypeHistory
            {
                Id = TypeId,
                Name = "SampleType",
                History = new Dictionary<ProtocolRange, ProtodefType?> { [Range] = root }
            };
        }

        public ProtocolRange GetSupportedProtocols() => Range;

        public IEnumerable<string> GetTypes() => [_type.Id];

        public IEnumerable<string> GetNativeTypes() => [];

        public Dictionary<string, Dictionary<string, PacketDefinition>> GetPackets() => new();

        public PacketDefinition GetPacket(string id) =>
            throw new NotSupportedException();

        public PacketDefinition GetPacket(string nameSpace, string name) =>
            throw new NotSupportedException();

        public TypeHistory GetTypeHistory(string id) => _type;

        public bool ContainsPacket(string id) => false;
    }
}
