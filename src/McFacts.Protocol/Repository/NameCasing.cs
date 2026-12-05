using System.Text.RegularExpressions;

namespace McFacts.Protocol.Repository;

public static partial class NameCasing
{
    public static string Pascalize(this string input) =>
        PascalizeRegex().Replace(input, match => match.Groups[1].Value.ToUpperInvariant());

    public static string Underscore(this string input)
    {
        var boundary1 = UnderscoreAcronymRegex().Replace(input, "$1_$2");
        var boundary2 = UnderscoreWordRegex().Replace(boundary1, "$1_$2");
        return ReplaceSeparators(boundary2).ToLowerInvariant();
    }

    private static string ReplaceSeparators(string value)
    {
        var chars = value.ToCharArray();
        for (var index = 0; index < chars.Length; index++)
            if (chars[index] == '-' || char.IsWhiteSpace(chars[index]))
                chars[index] = '_';

        return new string(chars);
    }

    [GeneratedRegex(@"(?:[ _-]+|^)([a-zA-Z])")]
    private static partial Regex PascalizeRegex();

    [GeneratedRegex(@"([\p{Lu}]+)([\p{Lu}][\p{Ll}])")]
    private static partial Regex UnderscoreAcronymRegex();

    [GeneratedRegex(@"([\p{Ll}\d])([\p{Lu}])")]
    private static partial Regex UnderscoreWordRegex();
}
