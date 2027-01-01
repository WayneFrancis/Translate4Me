namespace Translate4Me.Core;

public enum MandarinTone { First = 1, Second = 2, Third = 3, Fourth = 4 }

public sealed record SoundTarget(string Id, string Text, string Reading, string Meaning, string Cue,
    MandarinTone? Tone = null, bool EstimateVowel = false, VowelRole? Role = null)
{
    public string Display => string.IsNullOrWhiteSpace(Reading) ? Text : $"{Text} · {Reading}";
    public override string ToString() => Display;
}
public sealed record SoundDrill(string Id, string Culture, string Title, string Description, IReadOnlyList<SoundTarget> Targets)
{
    public override string ToString() => Title;
}

// Original, short contrast sets. Use real words/characters so a synthesized
// reference has a reasonable chance of pronouncing them. The cues are teaching
// prompts, not deductions about the learner's speech.
public static class SoundDrills
{
    public static IReadOnlyList<SoundDrill> All { get; } =
    [
        new("fr-vowels-l", "fr-FR", "French i / u / ou · lit, lu, loup",
            "Contrast three close vowels. Keep the vowel steady rather than sliding between sounds.",
            [
                new("lit", "lit", "/li/", "bed", "Keep the tongue high and forward, lips unrounded. Avoid turning the vowel into a glide.", EstimateVowel: true, Role: VowelRole.FrontUnrounded),
                new("lu", "lu", "/ly/", "read (past participle)", "Start with the tongue position of /i/, then round the lips without pulling the tongue back. Compare with loup.", EstimateVowel: true, Role: VowelRole.FrontRounded),
                new("loup", "loup", "/lu/", "wolf", "Round the lips and move the tongue back for /u/. The final p is silent. Compare with lu.", EstimateVowel: true, Role: VowelRole.BackRounded)
            ]),
        new("fr-vowels-s", "fr-FR", "French i / u / ou · si, su, sous",
            "The consonant stays the same. Listen for the vowel alone.",
            [
                new("si", "si", "/si/", "if", "Keep the tongue forward and the lips unrounded. Make a single steady vowel.", EstimateVowel: true, Role: VowelRole.FrontUnrounded),
                new("su", "su", "/sy/", "known (past participle)", "Round the lips while keeping the high front tongue position of si.", EstimateVowel: true, Role: VowelRole.FrontRounded),
                new("sous", "sous", "/su/", "under", "Use the rounded back vowel. The final s is silent here.", EstimateVowel: true, Role: VowelRole.BackRounded)
            ]),
        new("fr-nasals", "fr-FR", "Nasal vowels · bain, banc, bon",
            "Compare nasal vowel quality without adding an English-style final n. Vowel qualities vary by region.",
            [
                new("bain", "bain", "/bɛ̃/", "bath", "Let air resonate through the nose during the vowel. Keep the final n from becoming a separate consonant."),
                new("banc", "banc", "/bɑ̃/", "bench", "Listen for a different nasal vowel quality from bain. Do not pronounce a separate n or final c."),
                new("bon", "bon", "/bɔ̃/", "good", "Round the lips for the nasal vowel in bon. This is the first syllable of bonjour.")
            ]),
        new("fr-s-z", "fr-FR", "Voicing · s / z",
            "Listen to the middle consonant. A voiced fricative combines friction with vocal-fold vibration.",
            [
                new("poisson", "poisson", "/pwasɔ̃/", "fish", "Make the middle /s/ voiceless; avoid adding a buzz. Listen for the difference from poison."),
                new("poison", "poison", "/pwazɔ̃/", "poison", "Make the middle /z/ voiced. Keep the surrounding vowels similar to poisson.")
            ]),
        new("fr-ch-j", "fr-FR", "Voicing · ch / j",
            "Contrast a voiceless and a voiced fricative before the same rounded vowel.",
            [
                new("chou", "chou", "/ʃu/", "cabbage", "Let air flow through the narrow space without voicing the initial ch."),
                new("joue", "joue", "/ʒu/", "cheek", "Use a voiced fricative at the start, rather than a hard English j affricate.")
            ]),
        new("fr-r-l", "fr-FR", "French r / l",
            "Compare the opening consonants, then keep the /u/ vowel the same.",
            [
                new("roue", "roue", "/ʁu/", "wheel", "A common French r is made near the back of the mouth. Keep it relaxed; do not force a harsh gargle. Regional r variants also exist."),
                new("loue", "loue", "/lu/", "rents / praises", "Touch the tongue tip near the upper teeth for /l/. Keep the following vowel steady.")
            ]),
        new("fr-rhythm", "fr-FR", "Phrase rhythm and liaison",
            "Use the waveform and reference timing to practise smooth groups of syllables. These are phrase examples rather than minimal pairs.",
            [
                new("bonjour", "Bonjour", "/bɔ̃.ʒuʁ/", "Hello", "Make the first vowel nasal and the second vowel rounded. Listen for two syllables; do not add a separate n."),
                new("vous-avez", "Vous avez", "/vu.za.ve/", "You have", "Join vous and avez with a /z/ liaison. Compare the phrase's flow rather than stressing each word separately."),
                new("les-amis", "Les amis", "/le.za.mi/", "The friends", "Listen for the /z/ joining les and amis. Keep the group smooth.")
            ]),
        new("zh-ma-tones", "zh-CN", "Mandarin four tones · ma",
            "The same base syllable carries different meanings through pitch. Compare isolated contours; do not force a fixed absolute pitch.",
            [
                new("ma1", "妈", "mā · tone 1", "mother", "Start comfortably high in your own range and keep the voiced part relatively level.", MandarinTone.First),
                new("ma2", "麻", "má · tone 2", "hemp / numb", "Let the pitch rise through the voiced syllable; keep the vowel quality steady.", MandarinTone.Second),
                new("ma3", "马", "mǎ · tone 3", "horse", "Practise a low pitch with a dip and recovery in isolation. In connected speech the third tone is frequently low without a full rise.", MandarinTone.Third),
                new("ma4", "骂", "mà · tone 4", "scold", "Start higher and let pitch fall clearly. Do not compensate by shouting.", MandarinTone.Fourth)
            ]),
        new("zh-tang-tones", "zh-CN", "Mandarin four tones · tang",
            "Transfer the four pitch patterns to another syllable. The final ng and initial t are shared.",
            [
                new("tang1", "汤", "tāng · tone 1", "soup", "Keep the voiced contour relatively level.", MandarinTone.First),
                new("tang2", "糖", "táng · tone 2", "sugar", "Let the pitch rise smoothly.", MandarinTone.Second),
                new("tang3", "躺", "tǎng · tone 3", "lie down", "Aim low; practise a dip and late rise in isolation, without straining.", MandarinTone.Third),
                new("tang4", "烫", "tàng · tone 4", "scald / hot to touch", "Practise a falling pitch with a relaxed voice.", MandarinTone.Fourth)
            ]),
        new("zh-zh-z", "zh-CN", "Mandarin initials · zh / z",
            "Both examples have third tone. Compare the location of the initial consonant, not just the pitch.",
            [
                new("zhao3", "找", "zhǎo", "look for", "Use a tongue-tip articulation further back for zh than for z. Keep the final ao and low third-tone pattern."),
                new("zao3", "早", "zǎo", "early", "Use the more forward tongue-tip consonant z. Compare with zhǎo.")
            ]),
        new("zh-ch-c", "zh-CN", "Mandarin initials · ch / c",
            "Both examples use first tone and an aspirated consonant. Compare tongue position.",
            [
                new("chu1", "出", "chū", "go out", "Use the further-back tongue-tip articulation with a puff of air. Hold the vowel steady."),
                new("cu1", "粗", "cū", "coarse", "Use the more forward aspirated affricate. Keep the first-tone pitch pattern.")
            ]),
        new("zh-sh-s", "zh-CN", "Mandarin initials · sh / s",
            "Listen for the different fricatives; the exact following vowel qualities differ as well.",
            [
                new("shi4", "是", "shì", "to be / yes", "Place the tongue further back for sh, then let the fourth tone fall."),
                new("si4", "四", "sì", "four", "Use the more forward s sound. Preserve the falling tone.")
            ]),
        new("zh-u-umlaut", "zh-CN", "Mandarin finals · u / ü",
            "The words share the initial l and fourth tone. Distinguish the back and front rounded vowels.",
            [
                new("lu4", "路", "lù", "road", "Round the lips and keep the tongue toward the back for u.", EstimateVowel: true, Role: VowelRole.BackRounded),
                new("lv4", "绿", "lǜ", "green", "Keep the tongue high and forward as for i while rounding the lips for ü; use the falling tone.", EstimateVowel: true, Role: VowelRole.FrontRounded)
            ]),
        new("zh-tone-context", "zh-CN", "Mandarin tones in phrases",
            "Connected-speech tones change with context; do not apply an isolated-tone contour test to these phrases.",
            [
                new("nihao", "你好", "nǐ hǎo (often ní hǎo in speech)", "hello", "The first of two consecutive third tones usually becomes rising. Listen to both syllables as a group."),
                new("shuiguo", "水果", "shuǐ guǒ (often shuí guǒ in speech)", "fruit", "Another third-tone pair: practise the first syllable rising before the low second syllable."),
                new("xiexie", "谢谢", "xièxie", "thank you", "Listen to the falling first syllable and the lighter, often neutral second syllable.")
            ])
    ];

    public static IReadOnlyList<SoundDrill> ForCulture(string culture) =>
        All.Where(g => g.Culture.Equals(culture, StringComparison.OrdinalIgnoreCase)).ToArray();

    public static SoundTarget FromPhrase(Phrase phrase) =>
        new(phrase.Id, phrase.Text, "", phrase.Meaning, phrase.Note);
}

public sealed record SoundQuestion(SoundDrill Drill, SoundTarget Answer, IReadOnlyList<SoundTarget> Choices)
{
    public bool IsCorrect(SoundTarget selected) => selected.Id == Answer.Id;
}

public static class SoundPractice
{
    public static IReadOnlyList<SoundTarget> DueAndNew(SoundDrill drill, CourseProgress progress, DateTimeOffset now) =>
        drill.Targets.Where(t => progress.FindSoundReview(drill.Id, t.Id) is not { } e || e.DueUtc <= now).ToArray();

    public static SoundQuestion? Next(SoundDrill drill, CourseProgress progress, DateTimeOffset now, bool dueOnly,
        string? previousId = null, Random? random = null)
    {
        random ??= Random.Shared;
        var candidates = dueOnly ? DueAndNew(drill, progress, now) : drill.Targets;
        if (candidates.Count == 0) return null;
        var other = candidates.Where(t => t.Id != previousId).ToArray();
        if (other.Length > 0) candidates = other;
        // Prefer the earliest due items, with random ordering for unseen/equal dates.
        var answer = candidates.OrderBy(t => progress.FindSoundReview(drill.Id, t.Id)?.DueUtc ?? DateTimeOffset.MinValue)
            .ThenBy(_ => random.Next()).First();
        var choices = drill.Targets.OrderBy(_ => random.Next()).ToArray();
        return new(drill, answer, choices);
    }

    public static ReviewEntry Record(CourseProgress progress, SoundQuestion question, SoundTarget selected, DateTimeOffset now)
    {
        if (!question.Choices.Any(x => x.Id == selected.Id))
            throw new ArgumentException("Answer is not a choice in this sound drill.");
        var entry = progress.GetOrCreateSoundReview(question.Drill.Id, question.Answer.Id);
        ReviewScheduler.Apply(entry, question.IsCorrect(selected), now);
        return entry;
    }
}
