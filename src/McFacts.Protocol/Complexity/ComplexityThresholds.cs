namespace McFacts.Protocol.Complexity;

/// <summary>
/// Score bands for <see cref="ComplexityTier"/>: a score is <see cref="Classify">classified</see>
/// as the first band whose upper bound it does not exceed.
/// </summary>
/// <remarks>
/// The bands must stay ordered — <c>Tiny &lt; Easy &lt; Heavy</c> — otherwise a tier becomes
/// unreachable and every stats/graph label silently skips it. Scores are produced by
/// <see cref="PacketComplexityScorer"/>: one version range costs 10, a field 2, a mapper 5,
/// an option/array/switch 10/15/15.
/// </remarks>
/// <param name="TinyComplexityThreshold">Upper bound of <see cref="ComplexityTier.Tiny"/>: a single
/// range with up to five primitive fields, or one range with one option and one field.</param>
/// <param name="EasyComplexityThreshold">Upper bound of <see cref="ComplexityTier.Easy"/>: a plain
/// array (10 + fields + 15) or a handful of fields spread over two ranges.</param>
/// <param name="HeavyComplexityThreshold">Upper bound of <see cref="ComplexityTier.Medium"/>;
/// anything above is <see cref="ComplexityTier.Heavy"/>.</param>
public sealed record ComplexityThresholds(
    int TinyComplexityThreshold = 22,
    int EasyComplexityThreshold = 35,
    int HeavyComplexityThreshold = 50)
{
    public ComplexityTier Classify(int complexityScore)
    {
        if (TinyComplexityThreshold > 0 && complexityScore <= TinyComplexityThreshold)
            return ComplexityTier.Tiny;
        if (complexityScore <= EasyComplexityThreshold)
            return ComplexityTier.Easy;
        if (complexityScore <= HeavyComplexityThreshold)
            return ComplexityTier.Medium;
        return ComplexityTier.Heavy;
    }
}
