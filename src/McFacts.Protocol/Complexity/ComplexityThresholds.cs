using System;

namespace McFacts.Protocol.Complexity;

public sealed record ComplexityThresholds
{
    public ComplexityThresholds(
        int tinyComplexityThreshold = 22,
        int easyComplexityThreshold = 35,
        int heavyComplexityThreshold = 50)
    {
        if (tinyComplexityThreshold > easyComplexityThreshold ||
            easyComplexityThreshold > heavyComplexityThreshold)
            throw new ArgumentException(
                "Complexity thresholds must satisfy tiny <= easy <= heavy.");

        TinyComplexityThreshold = tinyComplexityThreshold;
        EasyComplexityThreshold = easyComplexityThreshold;
        HeavyComplexityThreshold = heavyComplexityThreshold;
    }

    public int TinyComplexityThreshold { get; }

    public int EasyComplexityThreshold { get; }

    public int HeavyComplexityThreshold { get; }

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
