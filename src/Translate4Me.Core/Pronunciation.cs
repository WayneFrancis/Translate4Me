using System.Text;
using System.Text.RegularExpressions;

namespace Translate4Me.Core;

public enum TranscriptDifference { Match, Substitution, Missing, Added }
public sealed record TranscriptToken(string? Expected, string? Recognized, TranscriptDifference Difference);
public sealed record TranscriptComparison(string ExpectedText, string RecognizedText, IReadOnlyList<TranscriptToken> Tokens)
{
    public bool IsMatch => Tokens.Count > 0 && Tokens.All(t => t.Difference == TranscriptDifference.Match);
    public int DifferenceCount => Tokens.Count(t => t.Difference != TranscriptDifference.Match);
}

/// <summary>Compares a recognizer transcript, not the acoustics of a pronunciation.</summary>
public static class TranscriptComparer
{
    public static TranscriptComparison Compare(Phrase phrase, string transcript, string culture)
    {
        var actual = Tokenize(transcript, culture);
        return new[] { phrase.Text }.Concat(phrase.AcceptedAnswers ?? [])
            .Select(expected => new TranscriptComparison(expected, transcript, Align(Tokenize(expected, culture), actual)))
            .OrderBy(result => result.DifferenceCount)
            .First();
    }

    private static string[] Tokenize(string text, string culture)
    {
        var normalized = text.Normalize(NormalizationForm.FormC).ToLowerInvariant();
        // Mandarin is not normally written with spaces between words. Compare characters
        // without claiming that a character corresponds to a single acoustic phoneme.
        if (culture.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            return normalized.EnumerateRunes().Where(Rune.IsLetterOrDigit).Select(r => r.ToString()).ToArray();
        return Regex.Matches(normalized, @"[\p{L}\p{M}\p{N}]+").Select(m => m.Value).ToArray();
    }

    private static IReadOnlyList<TranscriptToken> Align(string[] expected, string[] actual)
    {
        var costs = new int[expected.Length + 1, actual.Length + 1];
        for (var i = 0; i <= expected.Length; i++) costs[i, 0] = i;
        for (var j = 0; j <= actual.Length; j++) costs[0, j] = j;
        for (var i = 1; i <= expected.Length; i++)
        for (var j = 1; j <= actual.Length; j++)
            costs[i, j] = Math.Min(Math.Min(costs[i - 1, j] + 1, costs[i, j - 1] + 1),
                costs[i - 1, j - 1] + (expected[i - 1] == actual[j - 1] ? 0 : 1));

        var tokens = new List<TranscriptToken>();
        int left = expected.Length, right = actual.Length;
        while (left > 0 || right > 0)
        {
            if (left > 0 && right > 0 && expected[left - 1] == actual[right - 1] &&
                costs[left, right] == costs[left - 1, right - 1])
            {
                tokens.Add(new(expected[--left], actual[--right], TranscriptDifference.Match));
            }
            else if (left > 0 && right > 0 && costs[left, right] == costs[left - 1, right - 1] + 1)
                tokens.Add(new(expected[--left], actual[--right], TranscriptDifference.Substitution));
            else if (left > 0 && costs[left, right] == costs[left - 1, right] + 1)
                tokens.Add(new(expected[--left], null, TranscriptDifference.Missing));
            else
                tokens.Add(new(null, actual[--right], TranscriptDifference.Added));
        }
        tokens.Reverse();
        return tokens;
    }
}
