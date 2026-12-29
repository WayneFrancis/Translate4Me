using System.Globalization;

namespace Translate4Me.Core;

public enum VoiceMode { Automatic, Specific, Male, Female, Random }
public enum SpeakerGender { Unknown, Male, Female, Neutral }

public sealed class SpeechPreference
{
    public VoiceMode Mode { get; set; }
    public string? VoiceName { get; set; }
    public int NormalRate { get; set; } = 0;
    public int SlowRate { get; set; } = -4;

    public void Validate()
    {
        if (!Enum.IsDefined(Mode) || NormalRate is < -10 or > 10 || SlowRate is < -10 or > 10 || SlowRate > NormalRate)
            throw new InvalidDataException("Invalid speech preferences.");
    }
}

public sealed record VoiceDescriptor(string Name, string Culture, SpeakerGender Gender)
{
    public override string ToString() => $"{Name} · {Culture} · {Gender}";
}

public static class VoiceSelector
{
    public static IReadOnlyList<VoiceDescriptor> Matching(IEnumerable<VoiceDescriptor> voices, string culture)
    {
        var requested = CultureInfo.GetCultureInfo(culture);
        var available = voices.ToArray();
        var exact = available.Where(v => string.Equals(v.Culture, requested.Name, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (exact.Length > 0) return exact;

        // Chinese dialects can differ fundamentally (e.g. Mandarin and Cantonese).
        // Do not choose a different region as a fallback for Chinese.
        if (requested.TwoLetterISOLanguageName == "zh") return [];
        return available.Where(v => CultureInfo.GetCultureInfo(v.Culture).TwoLetterISOLanguageName
            == requested.TwoLetterISOLanguageName).ToArray();
    }

    public static VoiceDescriptor Choose(IEnumerable<VoiceDescriptor> allVoices, string culture,
        SpeechPreference preference, string? previousVoice = null, Random? random = null)
    {
        preference.Validate();
        var voices = Matching(allVoices, culture);
        if (voices.Count == 0)
            throw new InvalidOperationException($"No compatible installed desktop speech voice for {culture}. Add a Windows voice or use Google playback in Learn.");

        var candidates = preference.Mode switch
        {
            VoiceMode.Specific => voices.Where(v => v.Name == preference.VoiceName).ToArray(),
            VoiceMode.Male => voices.Where(v => v.Gender == SpeakerGender.Male).ToArray(),
            VoiceMode.Female => voices.Where(v => v.Gender == SpeakerGender.Female).ToArray(),
            _ => voices.ToArray()
        };
        if (candidates.Length == 0)
            throw new InvalidOperationException($"No installed {preference.Mode.ToString().ToLowerInvariant()} voice for {culture}. Choose another preference in Voice settings.");
        if (preference.Mode != VoiceMode.Random) return candidates[0];

        var otherVoices = candidates.Where(v => v.Name != previousVoice).ToArray();
        if (otherVoices.Length > 0) candidates = otherVoices;
        return candidates[(random ?? Random.Shared).Next(candidates.Length)];
    }
}
