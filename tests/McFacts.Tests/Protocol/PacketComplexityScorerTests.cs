using System.Collections.Generic;
using System.Linq;
using McFacts.Protocol.Complexity;
using McFacts.Protocol.Repository;
using Protodef;
using Protodef.Primitive;

namespace McFacts.Tests;

public class PacketComplexityScorerTests
{
    private static readonly ProtocolRange Range = new(735, 777);

    [Fact]
    public void NestedContainerIsNotScoredBelowFlatFields()
    {
        var flat = TypeFactory.Container(
            Enumerable.Range(0, 12).Select(i => ((string?)$"f{i}", (ProtodefType)new ProtodefVarInt())).ToArray());
        var nested = TypeFactory.Container(
            ("data", TypeFactory.Container(
                Enumerable.Range(0, 12).Select(i => ((string?)$"f{i}", (ProtodefType)new ProtodefVarInt())).ToArray())));

        var flatScore = PacketComplexityScorer.Compute(History(flat));
        var nestedScore = PacketComplexityScorer.Compute(History(nested));

        Assert.True(
            new ComplexityThresholds().Classify(nestedScore) >= new ComplexityThresholds().Classify(flatScore));
        Assert.True(nestedScore >= flatScore);
    }

    private static Dictionary<ProtocolRange, ProtodefType?> History(ProtodefType type) =>
        new() { [Range] = type };
}
