using System.Text.RegularExpressions;

namespace RogueToolbox;

/// <summary>
/// Which hotbar slot or inventory card holds an ingredient. A wrong ingredient ruins the potion, so only the
/// name itself counts, give or take one misread letter in a long one: "Scroom" is not "Snow Scroom".
/// </summary>
public static class IngredientName
{
    private const int LongEnoughForAMisread = 6;

    /// <summary>The place of the text that names the ingredient, or null. An exact reading wins.</summary>
    public static int? Find(string ingredient, IReadOnlyList<string> texts)
    {
        var wanted = Plain(ingredient);
        if (wanted.Length == 0) return null;
        for (var i = 0; i < texts.Count; i++)
            if (Plain(texts[i]) == wanted) return i;
        if (wanted.Length < LongEnoughForAMisread) return null;
        for (var i = 0; i < texts.Count; i++)
            if (OneLetterOff(Plain(texts[i]), wanted)) return i;
        return null;
    }

    // Without the stack's count, which may be read along with the name ("Scroom x3", "Scroom [3]").
    private static string Plain(string text) =>
        MoveMatcher.Normalize(Regex.Replace(text.Trim(), @"\s*[\[\(]?\s*[x×]?\s*\d+\s*[x×]?\s*[\]\)]?$", ""));

    private static bool OneLetterOff(string read, string wanted)
    {
        if (Math.Abs(read.Length - wanted.Length) > 1) return false;
        var start = 0;
        while (start < read.Length && start < wanted.Length && read[start] == wanted[start]) start++;
        var end = 0;
        while (end < read.Length - start && end < wanted.Length - start && read[^(end + 1)] == wanted[^(end + 1)]) end++;
        return Math.Max(read.Length, wanted.Length) - start - end <= 1;
    }
}
