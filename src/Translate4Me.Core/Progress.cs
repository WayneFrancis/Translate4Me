using System.Text.Json;

namespace Translate4Me.Core;

public sealed class LearningProgress
{
    public string? LastCourseId { get; set; }
    public RecognitionPreferences Recognition { get; set; } = new();
    public Dictionary<string, SpeechPreference> SpeechPreferences { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public SpeechPreference ForSpeech(string culture)
    {
        // Avoid mutating settings merely by viewing an unconfigured language.
        return SpeechPreferences.TryGetValue(culture, out var preference) ? preference : new();
    }
    public Dictionary<string, CourseProgress> Courses { get; set; } = new(StringComparer.Ordinal);
    public CourseProgress ForCourse(string id)
    {
        if (!Courses.TryGetValue(id, out var progress)) Courses[id] = progress = new();
        return progress;
    }
}
public sealed class CourseProgress
{
    public string? LastLessonId { get; set; }
    public string? LastPhraseId { get; set; }
    public Dictionary<string, Dictionary<string, ReviewEntry>> Reviews { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, Dictionary<string, ReviewEntry>> VocabularyReviews { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, Dictionary<string, ReviewEntry>> SoundReviews { get; set; } = new(StringComparer.Ordinal);
    public ReviewEntry? FindSoundReview(string groupId, string targetId) =>
        SoundReviews.TryGetValue(groupId, out var items) && items.TryGetValue(targetId, out var entry) ? entry : null;
    public ReviewEntry GetOrCreateSoundReview(string groupId, string targetId)
    {
        if (!SoundReviews.TryGetValue(groupId, out var items)) SoundReviews[groupId] = items = new(StringComparer.Ordinal);
        if (!items.TryGetValue(targetId, out var entry)) items[targetId] = entry = new();
        return entry;
    }
    public Dictionary<string, ConversationHistory> Conversations { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, AssessmentHistory> Assessments { get; set; } = new(StringComparer.Ordinal);
    public ReviewEntry? FindReview(string lessonId, string phraseId, bool vocabulary = false) =>
        (vocabulary ? VocabularyReviews : Reviews).TryGetValue(lessonId, out var entries) &&
        entries.TryGetValue(phraseId, out var entry) ? entry : null;
    public ReviewEntry GetOrCreateReview(string lessonId, string phraseId, bool vocabulary = false)
    {
        var records = vocabulary ? VocabularyReviews : Reviews;
        if (!records.TryGetValue(lessonId, out var entries)) records[lessonId] = entries = new(StringComparer.Ordinal);
        if (!entries.TryGetValue(phraseId, out var entry)) entries[phraseId] = entry = new();
        return entry;
    }

    public Dictionary<string, HashSet<string>> Completed { get; set; } = new(StringComparer.Ordinal);
    public bool IsComplete(string lessonId, string phraseId) => Completed.TryGetValue(lessonId, out var ids) && ids.Contains(phraseId);
    public void Mark(string lessonId, string phraseId)
    {
        if (!Completed.TryGetValue(lessonId, out var ids)) Completed[lessonId] = ids = new(StringComparer.Ordinal);
        ids.Add(phraseId);
    }
    public void Unmark(string lessonId, string phraseId)
    {
        if (!Completed.TryGetValue(lessonId, out var ids) || !ids.Remove(phraseId)) return;
        if (ids.Count == 0) Completed.Remove(lessonId);
    }
    public int Count(Lesson lesson) => lesson.Phrases.Count(p => IsComplete(lesson.Id, p.Id));
}

public sealed class ProgressStore(string path)
{
    public LearningProgress Load()
    {
        if (!File.Exists(path)) return new();
        var progress = JsonSerializer.Deserialize<LearningProgress>(File.ReadAllText(path))
            ?? throw new InvalidDataException("Progress file is empty.");
        if (progress.Courses is null || progress.SpeechPreferences is null ||
            progress.Courses.Values.Any(c => c is null || c.Completed is null || c.Reviews is null ||
                c.VocabularyReviews is null || c.SoundReviews is null || c.Assessments is null || c.Conversations is null ||
                c.Conversations.Values.Any(h => h is null || !h.IsValid()) ||
                c.Completed.Values.Any(v => v is null) || InvalidReviews(c.Reviews) || InvalidReviews(c.VocabularyReviews) || InvalidReviews(c.SoundReviews) ||
                c.Assessments.Values.Any(h => h is null || !h.IsValid())) ||
            progress.SpeechPreferences.Values.Any(p => p is null))
            throw new InvalidDataException("Invalid progress data.");
        foreach (var preference in progress.SpeechPreferences.Values) preference.Validate();
        progress.Recognition = (progress.Recognition ?? new()).Validated();
        return progress;
    }

    private static bool InvalidReviews(Dictionary<string, Dictionary<string, ReviewEntry>> records) =>
        records.Values.Any(entries => entries is null ||
            entries.Values.Any(e => e is null || e.Streak < 0 || e.Attempts < 0 ||
                e.Correct < 0 || e.Correct > e.Attempts || e.Streak > 6));

    public void Save(LearningProgress progress)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(progress, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, path, overwrite: true);
    }
}
